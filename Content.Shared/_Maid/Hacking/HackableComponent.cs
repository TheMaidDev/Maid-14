using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Maid.Hacking;

/// <summary>
/// Marks an entity (crate, panel, airlock...) that can be hacked via a minigame (<see cref="Game"/>: pipes or minesweeper).
/// Both games are shared per entity: every player sees and edits the same server-side board.
/// Runtime puzzle state is kept in the fields below (server only, not networked).
/// </summary>
[RegisterComponent]
public sealed partial class HackableComponent : Component
{
    [DataField]
    public HackDifficulty Difficulty = HackDifficulty.Easy;

    /// <summary>
    /// Time limit in seconds. If null, a default derived from <see cref="Difficulty"/> is used (60/120/180).
    /// </summary>
    [DataField]
    public float? TimeLimit;

    /// <summary>Which minigame is played.</summary>
    [DataField]
    public HackGame Game = HackGame.Pipes;

    /// <summary>Look of the hacking window (colour scheme); sent to clients in <see cref="HackBuiState.Style"/>.</summary>
    [DataField]
    public HackStyle Style = HackStyle.Nanotrasen;

    /// <summary>
    /// Minesweeper only: the board is deliberately not no-guess. It contains exactly one unavoidable 50/50 and is
    /// otherwise solvable by logic (see <see cref="MinesweeperPuzzle.GenerateFiftyFifty"/>).
    /// </summary>
    [DataField]
    public bool FiftyFifty;

    /// <summary>
    /// Time a hack attempt takes before the puzzle UI opens (seconds). 0 = open immediately.
    /// </summary>
    [DataField]
    public float DoAfterDelay;

    /// <summary>
    /// Failed attempts (timeout or minesweeper mine hit) allowed before the entity becomes permanently hack-locked.
    /// 0 = unlimited. A successful hack (minigame or I.C.E. Breaker) resets the failure counter.
    /// </summary>
    [DataField]
    public int RetryCount;

    /// <summary>Runtime (server only): failed attempts since the last successful hack.</summary>
    public int Failures;

    /// <summary>True once <see cref="Failures"/> has reached a non-zero <see cref="RetryCount"/>.</summary>
    public bool HackLocked => IsRetryLocked(RetryCount, Failures);

    /// <summary>Retry-lock rule: a non-zero limit that the failure count has reached.</summary>
    public static bool IsRetryLocked(int retryCount, int failures)
    {
        return retryCount > 0 && failures >= retryCount;
    }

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
    /// instead of starting a new one (see <see cref="HackBuiState.LossDisplayTime"/>).
    /// </summary>
    public TimeSpan? LossEndAt;
}

[Serializable, NetSerializable]
public enum HackDifficulty : byte
{
    /// <summary>6x6</summary>
    Easy,
    /// <summary>10x10</summary>
    Medium,
    /// <summary>15x15</summary>
    Hard,
}

[Serializable, NetSerializable]
public enum HackGame : byte
{
    Pipes,
    Minesweeper,
}

/// <summary>Colour scheme of the hacking window: whose lock the player is breaking.</summary>
[Serializable, NetSerializable]
public enum HackStyle : byte
{
    /// <summary>Navy blue and white.</summary>
    Nanotrasen,
    /// <summary>Black and red.</summary>
    Syndicate,
}
