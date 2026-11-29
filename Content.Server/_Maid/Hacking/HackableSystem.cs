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
        SubscribeLocalEvent<HackableComponent, HackSubmitMessage>(OnSubmit);
        SubscribeLocalEvent<HackableComponent, HackMinesweeperSubmitMessage>(OnMinesweeperSubmit);
        SubscribeLocalEvent<HackableComponent, HackMineHitMessage>(OnMineHit);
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
        if (comp.Game == HackGame.Minesweeper)
        {
            comp.Size = MinesweeperPuzzle.SizeFor(comp.Difficulty);
            comp.Types = Array.Empty<byte>();
            comp.Rotations = Array.Empty<byte>();
            comp.Seed = _random.Next();
            comp.FirstX = -1;
            comp.FirstY = -1;
            comp.EndTime = _timing.CurTime + TimeSpan.FromSeconds(comp.TimeLimit ?? MinesweeperPuzzle.DefaultTime(comp.Difficulty));
            comp.LockedOut = false;
            return;
        }

        comp.Size = PipePuzzle.SizeFor(comp.Difficulty);
        PipePuzzle.Generate(comp.Size, _random, out comp.Types, out comp.Rotations);
        comp.EndTime = _timing.CurTime + TimeSpan.FromSeconds(comp.TimeLimit ?? PipePuzzle.DefaultTime(comp.Difficulty));
        comp.LockedOut = false;
    }

    private void PushState(Entity<HackableComponent> ent)
    {
        var comp = ent.Comp;
        var mines = comp.Game == HackGame.Minesweeper ? MinesweeperPuzzle.MinesFor(comp.Difficulty) : 0;
        var state = new HackBuiState(comp.Size, comp.Types, comp.Rotations, comp.EndTime ?? TimeSpan.Zero, comp.LockedOut,
            comp.Game, comp.Seed, mines);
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
            if (comp.Game == HackGame.Pipes)
                PipePuzzle.Scramble(comp.Size, comp.Types, comp.Rotations, _random);
            PushState((uid, comp));
        }
    }

    private void OnSubmit(Entity<HackableComponent> ent, ref HackSubmitMessage msg)
    {
        var comp = ent.Comp;
        var user = msg.Actor;

        if (comp.Game != HackGame.Pipes)
            return;

        if (comp.LockedOut || comp.Size == 0 || comp.EndTime is not { } end || end <= _timing.CurTime)
            return;

        if (msg.Rotations == null || msg.Rotations.Length != comp.Types.Length)
            return;

        if (!PipePuzzle.IsSolved(comp.Size, comp.Types, msg.Rotations))
            return;

        if (!_interaction.InRangeUnobstructed(user, ent.Owner))
            return;

        _ui.CloseUi(ent.Owner, HackUiKey.Key);
        comp.Types = Array.Empty<byte>();
        comp.Rotations = Array.Empty<byte>();
        comp.Size = 0;
        comp.EndTime = null;

        ApplyEffect(ent, user);
    }

    private bool CanPlayMinesweeper(Entity<HackableComponent> ent, int fx, int fy)
    {
        var comp = ent.Comp;
        if (comp.Game != HackGame.Minesweeper || comp.LockedOut || comp.Size == 0
            || comp.EndTime is not { } end || end <= _timing.CurTime)
            return false;

        if (fx < 0 || fy < 0 || fx >= comp.Size || fy >= comp.Size)
            return false;

        // The layout depends on the first click: remember it and refuse any other one afterwards.
        if (comp.FirstX < 0)
        {
            comp.FirstX = fx;
            comp.FirstY = fy;
        }

        return comp.FirstX == fx && comp.FirstY == fy;
    }

    private void OnMinesweeperSubmit(Entity<HackableComponent> ent, ref HackMinesweeperSubmitMessage msg)
    {
        var comp = ent.Comp;
        if (msg.Revealed == null || !_interaction.InRangeUnobstructed(msg.Actor, ent.Owner)
            || !CanPlayMinesweeper(ent, msg.FirstX, msg.FirstY))
            return;

        var mines = MinesweeperPuzzle.Generate(comp.Size, MinesweeperPuzzle.MinesFor(comp.Difficulty), comp.Seed, msg.FirstX, msg.FirstY);
        if (!MinesweeperPuzzle.IsSolved(comp.Size, mines, msg.Revealed))
            return;

        var user = msg.Actor;
        _ui.CloseUi(ent.Owner, HackUiKey.Key);
        comp.Types = Array.Empty<byte>();
        comp.Rotations = Array.Empty<byte>();
        comp.Size = 0;
        comp.EndTime = null;

        ApplyEffect(ent, user);
    }

    private void OnMineHit(Entity<HackableComponent> ent, ref HackMineHitMessage msg)
    {
        var comp = ent.Comp;
        if (!_interaction.InRangeUnobstructed(msg.Actor, ent.Owner)
            || !CanPlayMinesweeper(ent, msg.FirstX, msg.FirstY) || msg.X < 0 || msg.Y < 0 || msg.X >= comp.Size || msg.Y >= comp.Size)
            return;

        // Re-check on the server that the reported cell really is a mine.
        var mines = MinesweeperPuzzle.Generate(comp.Size, MinesweeperPuzzle.MinesFor(comp.Difficulty), comp.Seed, msg.FirstX, msg.FirstY);
        if (!mines[msg.Y * comp.Size + msg.X])
            return;

        comp.LockedOut = true;
        comp.EndTime = _timing.CurTime;
        PushState(ent);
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
