using Content.Server._Maid.MiniGames;
using Content.Server.Explosion.EntitySystems;
using Content.Shared._Maid.Hacking;
using Content.Shared._Maid.MiniGames;
using Content.Shared._Maid.Mood;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Lock;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Content.Shared.Wires;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server._Maid.Hacking;

/// <summary>
/// Hacking layer over the minigames: an entity with <see cref="HackableComponent"/> and a
/// <see cref="MiniGameComponent"/> can be hacked by playing its game. A win unlocks it, switches its access reader to
/// open access, opens the wires panel, writes the admin log (<see cref="LogType.MiniGameHack"/>, every participant)
/// and gives the winner a mood boost. The game itself lives in <see cref="MiniGameSystem"/>.
/// </summary>
public sealed class HackableSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly MiniGameSystem _miniGames = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly LockSystem _lock = default!;
    [Dependency] private readonly SharedWiresSystem _wires = default!;
    [Dependency] private readonly AccessReaderSystem _access = default!;
    [Dependency] private readonly ISharedAdminLogManager _adminLog = default!;
    [Dependency] private readonly ExplosionSystem _explosion = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedDestructibleSystem _destructible = default!;

    private readonly List<Entity<HackFailureExplosionComponent>> _detonate = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HackableComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<HackableComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<HackableComponent, HackDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<HackableComponent, LockToggledEvent>(OnLockToggled);
        SubscribeLocalEvent<HackableComponent, MiniGameStartAttemptEvent>(OnStartAttempt);
        SubscribeLocalEvent<HackableComponent, MiniGameWonEvent>(OnWon);
        SubscribeLocalEvent<HackableComponent, MiniGameRetriesExhaustedEvent>(OnRetriesExhausted);
        SubscribeLocalEvent<HackFailureExplosionComponent, MiniGameLostEvent>(OnLost);
    }

    /// <summary>
    /// The lock was opened by other means (ID, emag, our own win): the running attempt is pointless,
    /// so every window closes and the board resets. The failure counter is kept.
    /// </summary>
    private void OnLockToggled(Entity<HackableComponent> ent, ref LockToggledEvent args)
    {
        // Our own win unlocks the entity too: the windows then stay open with the success overlay until the timer.
        if (args.Locked || !TryComp<MiniGameComponent>(ent, out var game) || game.SuccessCloseAt != null)
            return;

        _miniGames.CloseAndReset((ent, game));
    }

    private void OnStartAttempt(Entity<HackableComponent> ent, ref MiniGameStartAttemptEvent args)
    {
        if (!CanHack(ent))
            args.Cancelled = true;
    }

    /// <summary>
    /// Whether there is anything left to hack (ignores the retry limit): an entity with a lock only while it is
    /// locked, an entity with access requirements only while they exist; never while a failure detonation is pending.
    /// </summary>
    public bool CanHack(EntityUid uid)
    {
        if (!HasComp<HackableComponent>(uid))
            return false;

        if (TryComp<HackFailureExplosionComponent>(uid, out var boom) && boom.ExplodeAt != null)
            return false;

        if (TryComp<LockComponent>(uid, out var lockComp))
            return lockComp.Locked;

        return !_access.GetMainAccessReader(uid, out var reader) || reader.Value.Comp.AccessLists.Count > 0;
    }

    private void OnGetVerbs(Entity<HackableComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        // Hands are needed (the do-after checks them too, but a zero delay skips it).
        if (!args.CanInteract || !args.CanAccess || !args.CanComplexInteract || args.Hands == null || !CanHack(ent)
            || !TryComp<MiniGameComponent>(ent, out var game))
            return;

        var user = args.User;
        var locked = game.RetriesExhausted;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("hack-verb"),
            Priority = 1,
            Disabled = locked,
            Message = locked ? Loc.GetString("hack-verb-locked") : null,
            Act = () => TryStartHack(ent, user),
        });
    }

    private void OnExamined(Entity<HackableComponent> ent, ref ExaminedEvent args)
    {
        if (!TryComp<MiniGameComponent>(ent, out var game) || game.RetryCount <= 0 || !args.IsInDetailsRange)
            return;

        if (game.RetriesExhausted)
        {
            args.PushMarkup(Loc.GetString("hack-examine-locked"));
            return;
        }

        if (game.Failures > 0)
            args.PushMarkup(Loc.GetString("hack-examine-attempts", ("left", game.RetryCount - game.Failures)));
    }

    private void OnRetriesExhausted(Entity<HackableComponent> ent, ref MiniGameRetriesExhaustedEvent args)
    {
        _popup.PopupEntity(Loc.GetString("hack-locked-popup"), ent, PopupType.MediumCaution);
    }

    /// <summary>
    /// Starts (or joins) a hack attempt for the user: the do-after if configured, otherwise the window at once.
    /// Returns false if refused right away (nothing to hack, out of retries, or the window could not be opened).
    /// </summary>
    public bool TryStartHack(Entity<HackableComponent> ent, EntityUid user)
    {
        if (!TryComp<MiniGameComponent>(ent, out var game) || !CanHack(ent))
            return false;

        if (game.RetriesExhausted)
        {
            _popup.PopupEntity(Loc.GetString("hack-locked-popup"), ent, user);
            return false;
        }

        // Still showing the win overlay of the previous attempt: nothing to start until it closes.
        if (game.SuccessCloseAt != null)
            return false;

        if (ent.Comp.DoAfterDelay <= 0f)
            return _miniGames.TryStart((ent, game), user);

        return _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, ent.Comp.DoAfterDelay, new HackDoAfterEvent(), ent, target: ent)
        {
            BreakOnMove = true,
            NeedHand = true,
        });
    }

    private void OnDoAfter(Entity<HackableComponent> ent, ref HackDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        if (TryComp<MiniGameComponent>(ent, out var game) && _interaction.InRangeUnobstructed(args.User, ent.Owner))
            _miniGames.TryStart((ent, game), args.User);
    }

    /// <summary>
    /// Applies the successful-hack effect directly, bypassing the minigame and the retry lock (I.C.E. Breaker).
    /// Returns false if there is nothing to hack (e.g. its lock is already open).
    /// </summary>
    public bool ForceHack(Entity<HackableComponent> ent, EntityUid user)
    {
        if (!CanHack(ent))
            return false;

        if (TryComp<MiniGameComponent>(ent, out var game))
        {
            // Still showing the previous win: nothing more to breach (and no second effect, log entry or charge).
            if (game.SuccessCloseAt != null)
                return false;

            // Goes through the game so that open windows show the win overlay; OnWon applies the effect.
            _miniGames.ForceWin((ent, game), user);
            return true;
        }

        ApplyWin(ent, user, new[] { user });
        return true;
    }

    private void OnWon(Entity<HackableComponent> ent, ref MiniGameWonEvent args)
    {
        ApplyWin(ent, args.Winner, args.Participants);
    }

    /// <summary>
    /// Effect of a successful hack: a locked <see cref="LockComponent"/> is unlocked, the access reader is switched to
    /// open access (its access lists are cleared), a closed wires panel is opened. Then the admin log entry and the
    /// winner's mood boost.
    /// </summary>
    private void ApplyWin(Entity<HackableComponent> ent, EntityUid winner, IReadOnlyList<EntityUid> participants)
    {
        _adminLog.Add(LogType.MiniGameHack, LogImpact.High,
            $"{ToPrettyString(winner):player} won the hacking minigame and gained access to {ToPrettyString(ent):target} (players: {FormatPlayers(participants)})");

        if (TryComp<LockComponent>(ent, out var lockComp) && lockComp.Locked)
            _lock.Unlock(ent, winner, lockComp);

        if (_access.GetMainAccessReader(ent, out var reader) && reader.Value.Comp.AccessLists.Count > 0)
            _access.ClearAccesses(reader.Value);

        if (TryComp<WiresPanelComponent>(ent, out var panel) && !panel.Open)
            _wires.TogglePanel(ent, panel, true, winner);

        if (ent.Comp.WinMood is { } mood)
            RaiseLocalEvent(winner, new MoodEffectEvent(mood));

        _popup.PopupEntity(Loc.GetString("hack-success"), ent, winner);
    }

    private string FormatPlayers(IReadOnlyList<EntityUid> players)
    {
        var names = new List<string>(players.Count);
        foreach (var player in players)
            names.Add(ToPrettyString(player));

        return string.Join(", ", names);
    }

    private void OnLost(Entity<HackFailureExplosionComponent> ent, ref MiniGameLostEvent args)
    {
        ent.Comp.ExplodeAt ??= _timing.CurTime + args.DisplayDelay;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Booby-trapped entities whose failure detonation is due. Only entities with the component are iterated.
        _detonate.Clear();
        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<HackFailureExplosionComponent>();
        while (query.MoveNext(out var uid, out var boom))
        {
            if (boom.ExplodeAt is { } at && at <= curTime)
                _detonate.Add((uid, boom));
        }

        foreach (var ent in _detonate)
            Detonate(ent);
    }

    /// <summary>
    /// Failure detonation (<see cref="HackFailureExplosionComponent"/>): closes every window, deletes the contents
    /// (mobs are ejected instead), queues a small explosion at the entity and destroys it.
    /// </summary>
    private void Detonate(Entity<HackFailureExplosionComponent> ent)
    {
        ent.Comp.ExplodeAt = null;
        if (TerminatingOrDeleted(ent))
            return;

        _miniGames.CloseUi(ent);

        if (TryComp<ContainerManagerComponent>(ent, out var containers))
        {
            foreach (var container in _container.GetAllContainers(ent, containers))
            {
                foreach (var contained in new List<EntityUid>(container.ContainedEntities))
                {
                    // Nobody gets deleted for hiding in a crate: they are thrown out and take the blast.
                    if (HasComp<MobStateComponent>(contained))
                        _container.Remove(contained, container, force: true);
                    else
                        Del(contained);
                }
            }
        }

        _explosion.QueueExplosion(ent.Owner, ent.Comp.ExplosionType, ent.Comp.TotalIntensity, ent.Comp.IntensitySlope,
            ent.Comp.MaxIntensity, maxTileBreak: 0, canCreateVacuum: false);

        if (!_destructible.DestroyEntity(ent))
            QueueDel(ent);
    }
}
