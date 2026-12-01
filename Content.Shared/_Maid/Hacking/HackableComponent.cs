using Content.Shared._Maid.Mood;
using Robust.Shared.Prototypes;

namespace Content.Shared._Maid.Hacking;

/// <summary>
/// Marks an entity (crate, airlock, panel...) whose lock can be broken by playing its
/// <see cref="Content.Shared._Maid.MiniGames.MiniGameComponent"/>. Adds the "Hack" verb and applies the effect of a win:
/// unlocks the entity, switches an access reader to open access and opens the wires panel, then writes the admin log
/// and gives the winner a mood boost. The game itself (kind, difficulty, style, time limit, retries) is configured on
/// the minigame component.
/// </summary>
[RegisterComponent]
public sealed partial class HackableComponent : Component
{
    /// <summary>Time a hack attempt takes before the puzzle UI opens (seconds). 0 = open immediately.</summary>
    [DataField]
    public float DoAfterDelay;

    /// <summary>Mood effect for the player who made the winning move. Null = none.</summary>
    [DataField]
    public ProtoId<MoodEffectPrototype>? WinMood = "HackedSecurity";
}
