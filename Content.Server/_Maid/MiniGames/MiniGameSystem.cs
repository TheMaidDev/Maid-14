using Content.Shared._Maid.MiniGames;
using Content.Shared.ActionBlocker;
using Content.Shared.Interaction;
using Robust.Server.GameObjects;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Maid.MiniGames;

/// <summary>
/// Server logic of the minigames (pipes, minesweeper). Puzzle state lives in <see cref="MiniGameComponent"/>
/// and is server-authoritative for both games: clients send single moves, the server applies them to the shared
/// board, checks for completion and pushes the new state to every viewer. What a win or loss means is up to
/// whoever listens to <see cref="MiniGameWonEvent"/> and <see cref="MiniGameLostEvent"/> (hacking, arcade machines...).
/// </summary>
public sealed class MiniGameSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;
    [Dependency] private readonly ActionBlockerSystem _blocker = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;

    private readonly List<Entity<MiniGameComponent>> _expired = new();
    private readonly List<Entity<MiniGameComponent>> _successDone = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MiniGameComponent, MiniGameRotateMessage>(OnRotate);
        SubscribeLocalEvent<MiniGameComponent, MiniGameMinesweeperActionMessage>(OnMinesweeperAction);
    }

    /// <summary>
    /// Opens the window for the user and starts a new board unless one is running (or the lost one is still shown).
    /// Returns false if refused right away: still showing the previous win, out of retries, vetoed by a
    /// <see cref="MiniGameStartAttemptEvent"/> handler, or the window could not be opened.
    /// </summary>
    public bool TryStart(Entity<MiniGameComponent> ent, EntityUid user)
    {
        if (!CanStart(ent, user))
            return false;

        // Open first: if the window is refused (can't interact, no UI entry) no attempt may start,
        // otherwise it would run unseen and count as a failure when it expires.
        if (!_ui.TryOpenUi(ent.Owner, MiniGameUiKey.Key, user))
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

    /// <summary>
    /// Whether <see cref="TryStart"/> would be accepted (ignores the window itself): not showing a win overlay,
    /// not out of retries, not vetoed.
    /// </summary>
    public bool CanStart(Entity<MiniGameComponent> ent, EntityUid user)
    {
        if (ent.Comp.SuccessCloseAt != null || ent.Comp.RetriesExhausted)
            return false;

        var attempt = new MiniGameStartAttemptEvent(user);
        RaiseLocalEvent(ent, ref attempt);
        return !attempt.Cancelled;
    }

    /// <summary>Closes every window and drops the current board (the failure counter is kept).</summary>
    public void CloseAndReset(Entity<MiniGameComponent> ent)
    {
        _ui.CloseUi(ent.Owner, MiniGameUiKey.Key);
        ResetBoard(ent);
    }

    /// <summary>Closes every window of the entity (the board is kept).</summary>
    public void CloseUi(EntityUid uid)
    {
        _ui.CloseUi(uid, MiniGameUiKey.Key);
    }

    /// <summary>
    /// Wins the game without playing it, e.g. with an I.C.E. Breaker; ignores the retry limit.
    /// <paramref name="user"/> is the winner and the only participant.
    /// </summary>
    public void ForceWin(Entity<MiniGameComponent> ent, EntityUid user)
    {
        ent.Comp.Participants.Clear();
        Succeed(ent, user);
    }

    private void NewPuzzle(Entity<MiniGameComponent> ent)
    {
        var comp = ent.Comp;
        EnsureComp<ActiveMiniGameComponent>(ent);
        comp.Attempt++;
        comp.RotateAcks.Clear();
        comp.Participants.Clear();
        comp.LastPlayer = null;
        comp.SuccessCloseAt = null;
        comp.LossEndAt = null;
        if (comp.Game == MiniGameType.Minesweeper)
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

    private void PushState(Entity<MiniGameComponent> ent)
    {
        _ui.SetUiState(ent.Owner, MiniGameUiKey.Key, BuildState(ent, false));
    }

    private MiniGameBuiState BuildState(Entity<MiniGameComponent> ent, bool solved)
    {
        var comp = ent.Comp;
        var mines = 0;
        byte[]? cells = null;
        var lost = false;
        if (comp.Game == MiniGameType.Minesweeper && comp.Size > 0)
        {
            mines = MinesweeperPuzzle.MinesFor(comp.Difficulty);
            lost = comp.HitIndex >= 0;
            cells = MinesweeperPuzzle.ToCells(comp.Size, comp.Mines, comp.Revealed, comp.Marks, lost, comp.HitIndex);
        }

        var state = new MiniGameBuiState(comp.Size, comp.Types, comp.Rotations, comp.EndTime ?? TimeSpan.Zero, comp.LockedOut,
            comp.Game, mines, cells, lost, comp.RetriesExhausted)
        {
            Solved = solved,
            Style = comp.Style,
            Attempt = comp.Attempt,
            Source = comp.Ends.Source,
            SourceSide = comp.Ends.SourceSide,
            Sink = comp.Ends.Sink,
            SinkSide = comp.Ends.SinkSide,
            LossStart = lost && comp.LossEndAt is { } lossEnd ? lossEnd - MiniGameBuiState.LossDisplayTime : TimeSpan.Zero,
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

        // Only running attempts carry ActiveMiniGame; expired ones are collected first, then locked out.
        var curTime = _timing.CurTime;
        _expired.Clear();
        _successDone.Clear();
        var query = EntityQueryEnumerator<ActiveMiniGameComponent, MiniGameComponent>();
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
            RemComp<ActiveMiniGameComponent>(ent);
            ent.Comp.SuccessCloseAt = null;
            _ui.CloseUi(ent.Owner, MiniGameUiKey.Key);
        }

        foreach (var ent in _expired)
        {
            RemComp<ActiveMiniGameComponent>(ent);
            var comp = ent.Comp;
            if (comp.LockedOut || comp.EndTime == null)
                continue; // Stale marker: already ended by a mine hit or a reset.

            comp.LockedOut = true;
            if (comp.Game == MiniGameType.Pipes)
                PipePuzzle.Scramble(comp.Size, comp.Types, comp.Rotations, comp.Ends, _random);
            RegisterFailure(ent, TimeSpan.Zero);
            PushState(ent);
        }
    }

    private void OnRotate(Entity<MiniGameComponent> ent, ref MiniGameRotateMessage msg)
    {
        var comp = ent.Comp;
        var user = msg.Actor;

        if (comp.Game != MiniGameType.Pipes)
            return;

        if (comp.LockedOut || comp.Size == 0 || comp.EndTime is not { } end || end <= _timing.CurTime)
            return;

        if (msg.Attempt != comp.Attempt || msg.Index < 0 || msg.Index >= comp.Rotations.Length)
            return;

        // The BUI only checks plain interaction; the games need hands and a mind (the opening verbs require this too).
        if (!_blocker.CanComplexInteract(user))
            return;

        if (!_interaction.InRangeUnobstructed(user, ent.Owner))
        {
            // Out of reach (the BUI auto-close range is wider): close this window instead of re-pushing state to all.
            _ui.CloseUi(ent.Owner, MiniGameUiKey.Key, user);
            return;
        }

        RegisterPlayer(comp, user);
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
    private void OnMinesweeperAction(Entity<MiniGameComponent> ent, ref MiniGameMinesweeperActionMessage msg)
    {
        var comp = ent.Comp;
        var size = comp.Size;
        if (comp.Game != MiniGameType.Minesweeper || comp.LockedOut || size == 0
            || comp.EndTime is not { } end || end <= _timing.CurTime)
            return;

        if (msg.X < 0 || msg.Y < 0 || msg.X >= size || msg.Y >= size)
            return;

        var user = msg.Actor;
        if (!_blocker.CanComplexInteract(user))
            return;

        if (!_interaction.InRangeUnobstructed(user, ent.Owner))
        {
            _ui.CloseUi(ent.Owner, MiniGameUiKey.Key, user);
            return;
        }

        var i = msg.Y * size + msg.X;
        if (msg.Action is MinesweeperPuzzle.ActionMark or MinesweeperPuzzle.ActionReveal or MinesweeperPuzzle.ActionChord)
            RegisterPlayer(comp, user);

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

    private static int FirstRevealedMine(MiniGameComponent comp)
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
    /// <see cref="MiniGameBuiState.LossDisplayTime"/> so windows can play the explosion sequence before the lock panel.
    /// </summary>
    private void Lose(Entity<MiniGameComponent> ent, int hitIndex)
    {
        ent.Comp.HitIndex = hitIndex;
        ent.Comp.LockedOut = true;
        ent.Comp.EndTime = _timing.CurTime;
        ent.Comp.LossEndAt = _timing.CurTime + MiniGameBuiState.LossDisplayTime;
        RemComp<ActiveMiniGameComponent>(ent);
        RegisterFailure(ent, MiniGameBuiState.LossDisplayTime);
    }

    /// <summary>
    /// Counts one failed attempt (timeout or mine hit) and raises <see cref="MiniGameLostEvent"/>. Reaching
    /// <see cref="MiniGameComponent.RetryCount"/> raises <see cref="MiniGameRetriesExhaustedEvent"/>; the caller pushes
    /// the state, which turns open windows into the permanent lock panel.
    /// </summary>
    private void RegisterFailure(Entity<MiniGameComponent> ent, TimeSpan displayDelay)
    {
        var lost = new MiniGameLostEvent(displayDelay);
        RaiseLocalEvent(ent, ref lost);

        if (ent.Comp.RetryCount <= 0)
            return;

        ent.Comp.Failures++;
        if (ent.Comp.RetriesExhausted)
        {
            var exhausted = new MiniGameRetriesExhaustedEvent();
            RaiseLocalEvent(ent, ref exhausted);
        }
    }

    /// <summary>
    /// Win: resets the board and the failure counter and raises <see cref="MiniGameWonEvent"/>. Open windows get a
    /// final <see cref="MiniGameBuiState.Solved"/> state (the last board plus the success overlay); they close themselves
    /// after <see cref="MiniGameBuiState.SuccessDisplayTime"/>, and the server closes the UI at that time as a backstop.
    /// Until then no new attempt can start, so nobody sees a stale solved board as a live one.
    /// </summary>
    private void Succeed(Entity<MiniGameComponent> ent, EntityUid user)
    {
        var solvedState = _ui.IsUiOpen(ent.Owner, MiniGameUiKey.Key) ? BuildState(ent, true) : null;
        var participants = new List<EntityUid>(ent.Comp.Participants);
        if (!participants.Contains(user))
            participants.Add(user);

        ResetBoard(ent);
        ent.Comp.Failures = 0;

        if (solvedState != null)
        {
            ent.Comp.SuccessCloseAt = _timing.CurTime + MiniGameBuiState.SuccessDisplayTime;
            EnsureComp<ActiveMiniGameComponent>(ent);
            _ui.SetUiState(ent.Owner, MiniGameUiKey.Key, solvedState);
        }

        var won = new MiniGameWonEvent(user, participants);
        RaiseLocalEvent(ent, ref won);
    }

    /// <summary>Remembers who played the board (for <see cref="MiniGameWonEvent.Participants"/>).</summary>
    private static void RegisterPlayer(MiniGameComponent comp, EntityUid user)
    {
        comp.LastPlayer = user;
        if (!comp.Participants.Contains(user))
            comp.Participants.Add(user);
    }

    private void ResetBoard(Entity<MiniGameComponent> ent)
    {
        RemComp<ActiveMiniGameComponent>(ent);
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
        comp.Participants.Clear();
        comp.LastPlayer = null;
    }
}
