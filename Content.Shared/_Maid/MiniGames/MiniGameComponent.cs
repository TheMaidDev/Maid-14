using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Maid.MiniGames;

/// <summary>
/// A playable minigame on an entity (<see cref="Game"/>: pipes or minesweeper). It knows nothing about what a win
/// means: the server system raises <see cref="MiniGameWonEvent"/> / <see cref="MiniGameLostEvent"/> and other systems
/// (hacking, arcade machines...) react to them. Both games are shared per entity: every player sees and edits the
/// same server-side board. Runtime puzzle state is kept in the fields below (server only, not networked);
/// the component itself is networked (empty state) so clients can read the prototype's style.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class MiniGameComponent : Component
{
    [DataField]
    public MiniGameDifficulty Difficulty = MiniGameDifficulty.Easy;

    /// <summary>
    /// Time limit in seconds. If null, a default derived from <see cref="Difficulty"/> is used (60/120/180).
    /// </summary>
    [DataField]
    public float? TimeLimit;

    /// <summary>Which minigame is played.</summary>
    [DataField]
    public MiniGameType Game = MiniGameType.Pipes;

    /// <summary>Look of the window (colour scheme); sent to clients in <see cref="MiniGameBuiState.Style"/>.</summary>
    [DataField]
    public MiniGameStyle Style = MiniGameStyle.Nanotrasen;

    /// <summary>
    /// Minesweeper only: the board is deliberately not no-guess. It contains exactly one unavoidable 50/50 and is
    /// otherwise solvable by logic (see <see cref="MinesweeperPuzzle.GenerateFiftyFifty"/>).
    /// </summary>
    [DataField]
    public bool FiftyFifty;

    /// <summary>
    /// Failed attempts (timeout or minesweeper mine hit) allowed before the entity runs out of retries and no new attempt can start.
    /// 0 = unlimited. A win resets the failure counter.
    /// </summary>
    [DataField]
    public int RetryCount;

    /// <summary>Runtime (server only): failed attempts since the last win.</summary>
    public int Failures;

    /// <summary>True once <see cref="Failures"/> has reached a non-zero <see cref="RetryCount"/>.</summary>
    public bool RetriesExhausted => IsRetryLocked(RetryCount, Failures);

    /// <summary>Retry-lock rule: a non-zero limit that the failure count has reached.</summary>
    public static bool IsRetryLocked(int retryCount, int failures)
    {
        return retryCount > 0 && failures >= retryCount;
    }

    /// <summary>
    /// Runtime (server only): everybody who made a move on the current board, in order of their first move.
    /// Cleared when a new board starts.
    /// </summary>
    public List<EntityUid> Participants = new();

    /// <summary>Runtime (server only): the player who made the latest move on the current board.</summary>
    public EntityUid? LastPlayer;

    // Runtime (server only, not serialized). Pipes: the shared board, mutated by every rotation.
    public byte[] Types = Array.Empty<byte>();
    public byte[] Rotations = Array.Empty<byte>();
    public int Size;
    public TimeSpan? EndTime;
    public bool LockedOut;
    /// <summary>Pipes: where source A enters and sink B leaves the grid.</summary>
    public PipeEnds Ends;
    /// <summary>Incremented by every new board; lets clients and moves tell boards apart.</summary>
    public int Attempt;
    /// <summary>Pipes: last processed rotate sequence number per player (client prediction acks).</summary>
    public Dictionary<EntityUid, int> RotateAcks = new();
    /// <summary>
    /// Set after a success while windows show the success overlay; the server closes the UI at this time.
    /// No new attempt can start until then.
    /// </summary>
    public TimeSpan? SuccessCloseAt;

    // Minesweeper runtime: one shared board for everybody using this entity (server only).
    public int Seed;
    /// <summary>Null until the first reveal (mines are placed after it).</summary>
    public bool[]? Mines;
    public bool[] Revealed = Array.Empty<bool>();
    /// <summary>0 none, 1 flag, 2 question mark.</summary>
    public byte[] Marks = Array.Empty<byte>();
    public int HitIndex = -1;
    /// <summary>
    /// Set by a mine hit: until then windows play the loss animation, and opening the entity joins the lost board
    /// instead of starting a new one (see <see cref="MiniGameBuiState.LossDisplayTime"/>).
    /// </summary>
    public TimeSpan? LossEndAt;
}

[Serializable, NetSerializable]
public enum MiniGameDifficulty : byte
{
    /// <summary>6x6</summary>
    Easy,
    /// <summary>10x10</summary>
    Medium,
    /// <summary>15x15</summary>
    Hard,
}

[Serializable, NetSerializable]
public enum MiniGameType : byte
{
    Pipes,
    Minesweeper,
}

/// <summary>Colour scheme of the minigame window.</summary>
[Serializable, NetSerializable]
public enum MiniGameStyle : byte
{
    /// <summary>Navy blue and white.</summary>
    Nanotrasen,
    /// <summary>Black and red.</summary>
    Syndicate,
}

/// <summary>
/// Raised on the minigame entity before a new attempt can start; cancel it to refuse (e.g. nothing left to hack).
/// Windows that are already open are not affected.
/// </summary>
[ByRefEvent]
public record struct MiniGameStartAttemptEvent(EntityUid User, bool Cancelled = false);

/// <summary>
/// Raised on the minigame entity when the board is solved (or the win is forced via
/// <c>MiniGameSystem.ForceWin</c>). <see cref="Winner"/> made the last move; <see cref="Participants"/> is everybody
/// who played the board, including the winner (a forced win has only the winner).
/// </summary>
[ByRefEvent]
public readonly record struct MiniGameWonEvent(EntityUid Winner, IReadOnlyList<EntityUid> Participants);

/// <summary>
/// Raised on the minigame entity when an attempt fails (time ran out or a mine was hit).
/// <see cref="DisplayDelay"/> is how long clients still play the loss animation (zero for a timeout).
/// </summary>
[ByRefEvent]
public readonly record struct MiniGameLostEvent(TimeSpan DisplayDelay);

/// <summary>Raised on the minigame entity when it has just run out of retries.</summary>
[ByRefEvent]
public readonly record struct MiniGameRetriesExhaustedEvent;
