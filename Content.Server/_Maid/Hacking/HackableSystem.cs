using Content.Shared._Maid.Hacking;
using Content.Shared.Access.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.DoAfter;
using Content.Shared.Doors.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.Interaction;
using Content.Shared.Lock;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Content.Shared.Wires;
using Robust.Server.GameObjects;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._Maid.Hacking;

/// <summary>
/// Server logic of the pipe-puzzle hacking minigame. Puzzle state lives in <see cref="HackableComponent"/>;
/// the server is authoritative: solutions are always re-verified with <see cref="PipePuzzle.IsSolved"/>.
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

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HackableComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<HackableComponent, HackDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<HackableComponent, HackRotateMessage>(OnRotate);
    }

    private bool CanHack(Entity<HackableComponent> ent)
    {
        // Locks: only hackable while locked. Everything else is always hackable.
        return !TryComp<LockComponent>(ent, out var lockComp) || lockComp.Locked;
    }

    private void OnGetVerbs(Entity<HackableComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || !CanHack(ent))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("hack-verb"),
            Priority = 1,
            Act = () => TryStartHack(ent, user),
        });
    }

    private void TryStartHack(Entity<HackableComponent> ent, EntityUid user)
    {
        if (ent.Comp.DoAfterDelay <= 0f)
        {
            StartHack(ent, user);
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, ent.Comp.DoAfterDelay, new HackDoAfterEvent(), ent, target: ent)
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
        if (CanHack(ent))
            StartHack(ent, args.User);
    }

    private void StartHack(Entity<HackableComponent> ent, EntityUid user)
    {
        var comp = ent.Comp;

        if (comp.Size == 0 || comp.LockedOut || (comp.EndTime != null && comp.EndTime <= _timing.CurTime))
        {
            NewPuzzle(ent);
        }

        _ui.TryOpenUi(ent.Owner, HackUiKey.Key, user);
        // Fresh state also needed if the UI was already open on the lockout screen.
        PushState(ent);
    }

    private void NewPuzzle(Entity<HackableComponent> ent)
    {
        var comp = ent.Comp;
        comp.Size = PipePuzzle.SizeFor(comp.Difficulty);
        PipePuzzle.Generate(comp.Size, _random, out comp.Types, out comp.Rotations);
        comp.EndTime = _timing.CurTime + TimeSpan.FromSeconds(comp.TimeLimit ?? PipePuzzle.DefaultTime(comp.Difficulty));
        comp.LockedOut = false;
    }

    private void PushState(Entity<HackableComponent> ent)
    {
        var comp = ent.Comp;
        var state = new HackBuiState(comp.Size, comp.Types, comp.Rotations, comp.EndTime ?? TimeSpan.Zero, comp.LockedOut);
        _ui.SetUiState(ent.Owner, HackUiKey.Key, state);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<HackableComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.EndTime is not { } end || comp.LockedOut || end > curTime)
                continue;

            comp.LockedOut = true;
            PipePuzzle.Scramble(comp.Size, comp.Types, comp.Rotations, _random);
            PushState((uid, comp));
        }
    }

    private void OnRotate(Entity<HackableComponent> ent, ref HackRotateMessage msg)
    {
        var comp = ent.Comp;
        var user = msg.Actor;

        if (comp.LockedOut || comp.Size == 0 || comp.EndTime is not { } end || end <= _timing.CurTime)
            return;

        if (msg.Index < 0 || msg.Index >= comp.Rotations.Length)
            return;

        if (!_interaction.InRangeUnobstructed(user, ent.Owner))
        {
            // Resend state so the client drops any optimistic rotation.
            PushState(ent);
            return;
        }

        var delta = msg.Clockwise ? 1 : 3;
        comp.Rotations[msg.Index] = (byte) ((comp.Rotations[msg.Index] + delta) & 3);

        if (!PipePuzzle.IsSolved(comp.Size, comp.Types, comp.Rotations))
        {
            // Shared puzzle: everyone with the UI open sees the change.
            PushState(ent);
            return;
        }

        _ui.CloseUi(ent.Owner, HackUiKey.Key);
        comp.Types = Array.Empty<byte>();
        comp.Rotations = Array.Empty<byte>();
        comp.Size = 0;
        comp.EndTime = null;

        ApplyEffect(ent, user);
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
