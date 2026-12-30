namespace Content.Server._Maid.Salvage;

/// <summary>
/// Keeps the scorching air of an expedition planet from heating up a creature that appeared there.
/// Anything else that heats or burns the creature still works.
/// </summary>
[RegisterComponent, Access(typeof(ExpeditionHeatProtectionSystem))]
public sealed partial class ExpeditionHeatProtectionComponent : Component
{
    /// <summary>
    /// The hottest the planet's air can feel to this creature, in kelvins.
    /// </summary>
    [DataField]
    public float MaxAirTemperature;
}
