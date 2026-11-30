using Content.Server.Explosion.EntitySystems;
using Content.Shared._Maid.Hacking;
using Content.Shared.Access.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Doors.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Lock;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Content.Shared.Wires;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._Maid.Hacking;

/// <summary>
/// Server logic of the hacking minigames (pipes, minesweeper). Puzzle state lives in <see cref="HackableComponent"/>
/// and is server-authoritative for both games: clients send single moves, the server applies them to the shared
/// board, checks for completion and pushes the new state to every viewer.
/// </summary>
public sealed class HackableSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly LockSystem _lock = default!;
    [Dependency] private readonly SharedWiresSystem _wires = default!;
    [Dependency] private readonly ExplosionSystem _explosion = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedDestructibleSystem _destructible = default!;

    private readonly List<Entity<HackableComponent>> _expired = new();
    private readonly List<Entity<HackableComponent>> _successDone = new();
    private readonly List<Entity<HackFailureExplosionComponent>> _detonate = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HackableComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<HackableComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<HackableComponent, HackDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<HackableComponent, HackRotateMessage>(OnRotate);
        SubscribeLocalEvent<HackableComponent, HackMinesweeperActionMessage>(OnMinesweeperAction);
        SubscribeLocalEvent<HackableComponent, LockToggledEvent>(OnLockToggled);
    }

    /// <summary>
    /// The lock was opened by other means (ID, emag, our own success): the running attempt is pointless,
    /// so every window closes and the board resets. The failure counter is kept.
    /// </summary>
    private void OnLockToggled(Entity<HackableComponent> ent, ref LockToggledEvent args)
    {
        // Our own success unlocks the entity too: the windows then stay open with the success overlay until the timer.
        if (args.Locked || ent.Comp.SuccessCloseAt != null)
            return;

        _ui.CloseUi(ent.Owner, HackUiKey.Key);
        ResetBoard(ent);
    }

    /// <summary>
    /// Whether the entity is in a hackable state at all (ignores the retry limit):
    /// entities with a lock only while locked, everything else always; never while a failure detonation is pending.
    /// </summary>
    public bool CanHack(Entity<HackableComponent> ent)
    {
        if (TryComp<HackFailureExplosionComponent>(ent, out var boom) && boom.ExplodeAt != null)
            return false;

        return !TryComp<LockComponent>(ent, out var lockComp) || lockComp.Locked;
    }

    private void OnGetVerbs(Entity<HackableComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        // Hands are needed (the do-after checks them too, but a zero delay skips it).
        if (!args.CanInteract || !args.CanAccess || !args.CanComplexInteract || args.Hands == null || !CanHack(ent))
            return;

        var user = args.User;
        var locked = ent.Comp.HackLocked;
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
        if (ent.Comp.RetryCount <= 0 || !args.IsInDetailsRange)
            return;

        if (ent.Comp.HackLocked)
        {
            args.PushMarkup(Loc.GetString("hack-examine-locked"));
            return;
        }

        if (ent.Comp.Failures > 0)
            args.PushMarkup(Loc.GetString("hack-examine-attempts", ("left", ent.Comp.RetryCount - ent.Comp.Failures)));
    }

    /// <summary>
    /// Starts (or joins) a hack attempt for the user: the do-after if configured, otherwise the window at once.
    /// Returns false if refused right away (not hackable, hack-locked, or the window could not be opened).
    /// </summary>
    public bool TryStartHack(Entity<HackableComponent> ent, EntityUid user)
    {
        // Still showing the success overlay of the previous attempt: nothing to start until it closes.
        if (!CanHack(ent) || ent.Comp.SuccessCloseAt != null)
            return false;

        if (ent.Comp.HackLocked)
        {
            _popup.PopupEntity(Loc.GetString("hack-locked-popup"), ent, user);
            return false;
        }

        if (ent.Comp.DoAfterDelay <= 0f)
            return StartHack(ent, user);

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
        if (CanHack(ent) && !ent.Comp.HackLocked && ent.Comp.SuccessCloseAt == null && _interaction.InRangeUnobstructed(args.User, ent.Owner))
            StartHack(ent, args.User);
    }

    private bool StartHack(Entity<HackableComponent> ent, EntityUid user)
    {
        // Open first: if the window is refused (can't interact, no UI entry) no attempt may start,
        // otherwise it would run unseen and count as a failure when it expires.
        if (!_ui.TryOpenUi(ent.Owner, HackUiKey.Key, user))
            return false;

        var comp = ent.Comp;
        // During the loss animation a joining viewer gets the lost board (and the rest of the animation), not a new one.
        var showingLoss = comp.LossEndAt is { } lossEnd && lossEnd > _timing.CurTime;
        if (comp.Size == 0 || (!showingLoss && (comp.LockedOut || (comp.EndTime != null && comp.EndTime <= _timing.CurTime))))
            NewPuzzle(ent);

        // Fresh state also needed if the UI was already open on the lockout screen.
        PushState(ent);
        return true;
    }

    private void NewPuzzle(Entity<HackableComponent> ent)
    {
        var comp = ent.Comp;
        EnsureComp<ActiveHackComponent>(ent);
        comp.Attempt++;
        comp.RotateAcks.Clear();
        comp.SuccessCloseAt = null;
        comp.LossEndAt = null;
        if (comp.Game == HackGame.Minesweeper)
        {
            comp.Size = MinesweeperPuzzle.SizeFor(comp.Difficulty);
            comp.Types = Array.Empty<byte>();
            comp.Rotations = Array.Empty<byte>();
            comp.Seed = _random.Next();
            comp.Mines = null;
            comp.Revealed = new bool[comp.Size * comp.Size];
            comp.Marks = new byte[comp.Size * comp.Size];
            comp.HitIndex = -1;
            comp.EndTime = _timing.CurTime + TimeSpan.FromSeconds(comp.TimeLimit ?? MinesweeperPuzzle.DefaultTime(comp.Difficulty));
            comp.LockedOut = false;
            return;
        }

        comp.Size = PipePuzzle.SizeFor(comp.Difficulty);
        PipePuzzle.Generate(comp.Size, _random, out comp.Types, out comp.Rotations, out comp.Ends);
        comp.EndTime = _timing.CurTime + TimeSpan.FromSeconds(comp.TimeLimit ?? PipePuzzle.DefaultTime(comp.Difficulty));
        comp.LockedOut = false;
    }

    private void PushState(Entity<HackableComponent> ent)
    {
        _ui.SetUiState(ent.Owner, HackUiKey.Key, BuildState(ent, false));
    }

    private HackBuiState BuildState(Entity<HackableComponent> ent, bool solved)
    {
        var comp = ent.Comp;
        var mines = 0;
        byte[]? cells = null;
        var lost = false;
        if (comp.Game == HackGame.Minesweeper && comp.Size > 0)
        {
            mines = MinesweeperPuzzle.MinesFor(comp.Difficulty);
            lost = comp.HitIndex >= 0;
            cells = MinesweeperPuzzle.ToCells(comp.Size, comp.Mines, comp.Revealed, comp.Marks, lost, comp.HitIndex);
        }

        var state = new HackBuiState(comp.Size, comp.Types, comp.Rotations, comp.EndTime ?? TimeSpan.Zero, comp.LockedOut,
            comp.Game, mines, cells, lost, comp.HackLocked)
        {
            Solved = solved,
            Style = comp.Style,
            Attempt = comp.Attempt,
            Source = comp.Ends.Source,
            SourceSide = comp.Ends.SourceSide,
            Sink = comp.Ends.Sink,
            SinkSide = comp.Ends.SinkSide,
            LossStart = lost && comp.LossEndAt is { } lossEnd ? lossEnd - HackBuiState.LossDisplayTime : TimeSpan.Zero,
        };

        foreach (var (actor, seq) in comp.RotateAcks)
        {
            if (TryGetNetEntity(actor, out var net))
                state.RotateAcks[net.Value] = seq;
        }

        return state;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Only running attempts carry ActiveHack; expired ones are collected first, then locked out.
        var curTime = _timing.CurTime;
        _expired.Clear();
        _successDone.Clear();
        var query = EntityQueryEnumerator<ActiveHackComponent, HackableComponent>();
        while (query.MoveNext(out var uid, out _, out var comp))
        {
            if (comp.SuccessCloseAt is { } closeAt)
            {
                if (closeAt <= curTime)
                    _successDone.Add((uid, comp));
                continue;
            }

            if (comp.LockedOut || comp.EndTime is not { } end || end <= curTime)
                _expired.Add((uid, comp));
        }

        // Success overlay shown long enough: close every window (clients normally close themselves first).
        foreach (var ent in _successDone)
        {
            RemComp<ActiveHackComponent>(ent);
            ent.Comp.SuccessCloseAt = null;
            _ui.CloseUi(ent.Owner, HackUiKey.Key);
        }

        foreach (var ent in _expired)
        {
            RemComp<ActiveHackComponent>(ent);
            var comp = ent.Comp;
            if (comp.LockedOut || comp.EndTime == null)
                continue; // Stale marker: already ended by a mine hit or a reset.

            comp.LockedOut = true;
            if (comp.Game == HackGame.Pipes)
                PipePuzzle.Scramble(comp.Size, comp.Types, comp.Rotations, comp.Ends, _random);
            RegisterFailure(ent, TimeSpan.Zero);
            PushState(ent);
        }

        // Booby-trapped entities whose failure detonation is due. Only entities with the component are iterated.
        _detonate.Clear();
        var boomQuery = EntityQueryEnumerator<HackFailureExplosionComponent>();
        while (boomQuery.MoveNext(out var uid, out var boom))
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

        _ui.CloseUi(ent.Owner, HackUiKey.Key);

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

    private void OnRotate(Entity<HackableComponent> ent, ref HackRotateMessage msg)
    {
        var comp = ent.Comp;
        var user = msg.Actor;

        if (comp.Game != HackGame.Pipes)
            return;

        if (comp.LockedOut || comp.Size == 0 || comp.EndTime is not { } end || end <= _timing.CurTime)
            return;

        if (msg.Attempt != comp.Attempt || msg.Index < 0 || msg.Index >= comp.Rotations.Length)
            return;

        if (!_interaction.InRangeUnobstructed(user, ent.Owner))
        {
            // Out of reach (the BUI auto-close range is wider): close this window instead of re-pushing state to all.
            _ui.CloseUi(ent.Owner, HackUiKey.Key, user);
            return;
        }

        var delta = msg.Clockwise ? 1 : 3;
        comp.Rotations[msg.Index] = (byte) ((comp.Rotations[msg.Index] + delta) & 3);
        // Ack for client prediction: the pushed state now includes this player's moves up to Seq.
        comp.RotateAcks[user] = msg.Seq;

        if (!PipePuzzle.IsSolved(comp.Size, comp.Types, comp.Rotations, comp.Ends))
        {
            // Shared puzzle: everyone with the UI open sees the change.
            PushState(ent);
            return;
        }

        Succeed(ent, user);
    }

    /// <summary>
    /// One move on the shared minesweeper board. The server owns the whole state (mines, revealed cells, marks),
    /// so every player using the entity sees and affects the same board.
    /// </summary>
    private void OnMinesweeperAction(Entity<HackableComponent> ent, ref HackMinesweeperActionMessage msg)
    {
        var comp = ent.Comp;
        var size = comp.Size;
        if (comp.Game != HackGame.Minesweeper || comp.LockedOut || size == 0
            || comp.EndTime is not { } end || end <= _timing.CurTime)
            return;

        if (msg.X < 0 || msg.Y < 0 || msg.X >= size || msg.Y >= size)
            return;

        var user = msg.Actor;
        if (!_interaction.InRangeUnobstructed(user, ent.Owner))
        {
            _ui.CloseUi(ent.Owner, HackUiKey.Key, user);
            return;
        }

        var i = msg.Y * size + msg.X;
        switch (msg.Action)
        {
            case MinesweeperPuzzle.ActionMark:
                if (comp.Revealed[i])
                    return;
                comp.Marks[i] = (byte) ((comp.Marks[i] + 1) % 3);
                break;

            case MinesweeperPuzzle.ActionReveal:
                if (comp.Revealed[i] || comp.Marks[i] == 1)
                    return;
                // Mines are placed after the first reveal, keeping that cell and its neighbours safe.
                // The 50/50 variant deliberately contains one forced guess; the default board needs none.
                comp.Mines ??= comp.FiftyFifty
                    ? MinesweeperPuzzle.GenerateFiftyFifty(size, MinesweeperPuzzle.MinesFor(comp.Difficulty), comp.Seed, msg.X, msg.Y, out _, out _)
                    : MinesweeperPuzzle.GenerateNoGuess(size, MinesweeperPuzzle.MinesFor(comp.Difficulty), comp.Seed, msg.X, msg.Y);
                if (MinesweeperPuzzle.Reveal(size, comp.Mines, comp.Revealed, comp.Marks, msg.X, msg.Y))
                    Lose(ent, i);
                break;

            case MinesweeperPuzzle.ActionChord:
                if (comp.Mines == null || !comp.Revealed[i])
                    return;
                if (MinesweeperPuzzle.Chord(size, comp.Mines, comp.Revealed, comp.Marks, msg.X, msg.Y))
                    Lose(ent, FirstRevealedMine(comp));
                break;

            default:
                return;
        }

        if (comp.Mines != null && !comp.LockedOut && MinesweeperPuzzle.IsSolved(size, comp.Mines, comp.Revealed))
        {
            Succeed(ent, user);
            return;
        }

        PushState(ent);
    }

    private static int FirstRevealedMine(HackableComponent comp)
    {
        for (var i = 0; i < comp.Revealed.Length; i++)
        {
            if (comp.Revealed[i] && comp.Mines![i])
                return i;
        }

        return -1;
    }

    /// <summary>
    /// Mine hit: the failure is counted at once (authoritative), but the lost board is kept for
    /// <see cref="HackBuiState.LossDisplayTime"/> so windows can play the explosion sequence before the lock panel.
    /// </summary>
    private void Lose(Entity<HackableComponent> ent, int hitIndex)
    {
        ent.Comp.HitIndex = hitIndex;
        ent.Comp.LockedOut = true;
        ent.Comp.EndTime = _timing.CurTime;
        ent.Comp.LossEndAt = _timing.CurTime + HackBuiState.LossDisplayTime;
        RemComp<ActiveHackComponent>(ent);
        RegisterFailure(ent, HackBuiState.LossDisplayTime);
    }

    /// <summary>
    /// Counts one failed attempt (timeout or mine hit). Reaching <see cref="HackableComponent.RetryCount"/>
    /// hack-locks the entity; the caller pushes the state, which turns open windows into the permanent lock panel.
    /// A booby-trapped entity is scheduled to detonate after <paramref name="detonateDelay"/>.
    /// </summary>
    private void RegisterFailure(Entity<HackableComponent> ent, TimeSpan detonateDelay)
    {
        if (TryComp<HackFailureExplosionComponent>(ent, out var boom))
            boom.ExplodeAt ??= _timing.CurTime + detonateDelay;

        if (ent.Comp.RetryCount <= 0)
            return;

        ent.Comp.Failures++;
        if (ent.Comp.HackLocked)
            _popup.PopupEntity(Loc.GetString("hack-locked-popup"), ent, PopupType.MediumCaution);
    }

    /// <summary>
    /// Successful hack: resets the board and the failure counter and applies the effect at once. Open windows get a
    /// final <see cref="HackBuiState.Solved"/> state (the last board plus the success overlay); they close themselves
    /// after <see cref="HackBuiState.SuccessDisplayTime"/>, and the server closes the UI at that time as a backstop.
    /// Until then no new attempt can start, so nobody sees a stale solved board as a live one.
    /// </summary>
    private void Succeed(Entity<HackableComponent> ent, EntityUid user)
    {
        var solvedState = _ui.IsUiOpen(ent.Owner, HackUiKey.Key) ? BuildState(ent, true) : null;
        ResetBoard(ent);
        ent.Comp.Failures = 0;

        if (solvedState != null)
        {
            ent.Comp.SuccessCloseAt = _timing.CurTime + HackBuiState.SuccessDisplayTime;
            EnsureComp<ActiveHackComponent>(ent);
            _ui.SetUiState(ent.Owner, HackUiKey.Key, solvedState);
        }

        ApplyEffect(ent, user);
    }

    /// <summary>
    /// Applies the successful-hack effect directly, bypassing the minigame and the retry lock (I.C.E. Breaker).
    /// Returns false if the entity is not in a hackable state (e.g. its lock is already open).
    /// </summary>
    public bool ForceHack(Entity<HackableComponent> ent, EntityUid user)
    {
        if (!CanHack(ent))
            return false;

        Succeed(ent, user);
        return true;
    }

    private void ResetBoard(Entity<HackableComponent> ent)
    {
        RemComp<ActiveHackComponent>(ent);
        var comp = ent.Comp;
        comp.LockedOut = false;
        comp.Types = Array.Empty<byte>();
        comp.Rotations = Array.Empty<byte>();
        comp.Mines = null;
        comp.Revealed = Array.Empty<bool>();
        comp.Marks = Array.Empty<byte>();
        comp.HitIndex = -1;
        comp.Size = 0;
        comp.EndTime = null;
        comp.RotateAcks.Clear();
        comp.SuccessCloseAt = null;
        comp.LossEndAt = null;
    }

    /// <summary>
    /// Effect of a successful hack:
    /// a locked <see cref="LockComponent"/> is unlocked; entities with an access reader or a door get an
    /// <see cref="EmagType.Access"/> emag event (clears access requirements); a closed wires panel is opened.
    /// </summary>
    private void ApplyEffect(Entity<HackableComponent> ent, EntityUid user)
    {
        if (TryComp<LockComponent>(ent, out var lockComp) && lockComp.Locked)
            _lock.Unlock(ent, user, lockComp);

        if (HasComp<AccessReaderComponent>(ent) || HasComp<DoorComponent>(ent))
        {
            var ev = new GotEmaggedEvent(user, EmagType.Access);
            RaiseLocalEvent(ent, ref ev);
        }

        if (TryComp<WiresPanelComponent>(ent, out var panel) && !panel.Open)
            _wires.TogglePanel(ent, panel, true, user);

        _popup.PopupEntity(Loc.GetString("hack-success"), ent, user);
    }
}
