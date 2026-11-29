using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Maid.Hacking;

/// <summary>
/// Marks an entity (crate, panel, airlock...) that can be hacked via the pipe puzzle minigame.
/// Server-side puzzle state is kept in <see cref="HackablePuzzleState"/> fields below (not networked).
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

    /// <summary>Runtime: seed of the current minesweeper board.</summary>
    public int Seed;

    /// <summary>Runtime: first clicked cell of the current minesweeper board (-1 until the first valid message).</summary>
    public int FirstX = -1;
    public int FirstY = -1;

    /// <summary>
    /// Time a hack attempt takes before the puzzle UI opens (seconds). 0 = open immediately.
    /// </summary>
    [DataField]
    public float DoAfterDelay;

    // Runtime (server only, not serialized).
    public byte[] Types = Array.Empty<byte>();
    public byte[] Rotations = Array.Empty<byte>();
    public int Size;
    public TimeSpan? EndTime;
    public bool LockedOut;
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
