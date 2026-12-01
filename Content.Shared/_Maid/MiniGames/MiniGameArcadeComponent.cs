using Robust.Shared.Prototypes;

namespace Content.Shared._Maid.MiniGames;

/// <summary>
/// Turns a powered machine with a <see cref="MiniGameComponent"/> into an arcade cabinet: using it plays the current
/// game, and a verb per entry of <see cref="Games"/> switches to that game. A win only pops up a message and cheers the
/// player up; nothing is unlocked. Server logic is in the server <c>MiniGameArcadeSystem</c>.
/// </summary>
[RegisterComponent]
public sealed partial class MiniGameArcadeComponent : Component
{
    /// <summary>Games the cabinet offers.</summary>
    [DataField]
    public List<MiniGameType> Games = new() { MiniGameType.Pipes, MiniGameType.Minesweeper };

    /// <summary>Mood effect of the player who made the winning move. Null = none.</summary>
    [DataField]
    public ProtoId<Mood.MoodEffectPrototype>? WinMood = "MiniGameWon";
}
