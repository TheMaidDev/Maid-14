using Robust.Shared.GameStates;

namespace Content.Shared._Maid.Turrets;

/// <summary>
/// NPCs ignore this turret as a target until it damages them;
/// after that the damaged NPC holds a grudge against it for <see cref="GrudgeDuration"/> (refreshed on every hit)
/// and treats it as hostile.
/// </summary>
[RegisterComponent]
public sealed partial class RetaliationTurretComponent : Component
{
    [DataField]
    public TimeSpan GrudgeDuration = TimeSpan.FromSeconds(30);
}
