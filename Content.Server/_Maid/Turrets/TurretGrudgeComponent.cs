namespace Content.Server._Maid.Turrets;

/// <summary>
/// Turrets (<see cref="Content.Shared._Maid.Turrets.RetaliationTurretComponent"/>) that damaged this NPC,
/// with the time each grudge ends.
/// </summary>
[RegisterComponent, Access(typeof(TurretRetaliationSystem))]
public sealed partial class TurretGrudgeComponent : Component
{
    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> Grudges = new();
}
