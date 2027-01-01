using Content.Goobstation.Maths.FixedPoint;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._Maid.Weapons.Melee.BloodDagger;

/// <summary>
/// A weapon that can land a critical hit, which drains blood from the victim and heals the attacker.
/// Every hit without a crit makes the next one a bit more likely.
/// </summary>
[RegisterComponent]
public sealed partial class BloodDaggerComponent : Component
{
    [DataField]
    public float CritChance = 0.4f;

    /// <summary>
    /// Added to the chance after every hit without a crit, a crit resets it.
    /// </summary>
    [DataField]
    public float CritChancePerMiss = 0.01f;

    [DataField]
    public float CritMultiplier = 2f;

    /// <summary>
    /// The least blood a crit can drain. The drained amount is also added to the damage of the crit.
    /// </summary>
    [DataField]
    public int MinDrain = 1;

    /// <summary>
    /// The most blood a crit can drain.
    /// </summary>
    [DataField]
    public int MaxDrain = 19;

    /// <summary>
    /// How much damage the attacker heals for every unit of drained blood.
    /// </summary>
    [DataField]
    public float HealPerDrain = 2f;

    [DataField]
    public ProtoId<DamageTypePrototype> CritType = "Slash";

    [DataField]
    public ProtoId<DamageGroupPrototype> HealGroup = "Brute";

    /// <summary>
    /// Hits without a crit since the last one.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public int Misses;

    /// <summary>
    /// How much blood the last crit takes from each victim, if the hit isn't blocked.
    /// </summary>
    [ViewVariables]
    public Dictionary<EntityUid, FixedPoint2> Drains = new();
}
