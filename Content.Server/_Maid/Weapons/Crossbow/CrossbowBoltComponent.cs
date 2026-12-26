using Content.Shared.Damage;
using Robust.Shared.Physics;

namespace Content.Server._Maid.Weapons.Crossbow;

/// <summary>
/// Turns an ordinary item shot from a crossbow into a bolt until it lands or is pulled out.
/// </summary>
[RegisterComponent, Access(typeof(CrossbowBoltSystem))]
public sealed partial class CrossbowBoltComponent : Component
{
    [ViewVariables]
    public DamageSpecifier Damage = new();

    /// <summary>
    /// Whether the bolt has enough power to carry the first mob it hits along.
    /// </summary>
    [ViewVariables]
    public bool Impales;

    /// <summary>
    /// The mob being carried by the bolt.
    /// </summary>
    [ViewVariables]
    public EntityUid? Victim;

    [ViewVariables]
    public BodyType VictimBodyType;

    /// <summary>
    /// The bolt went into something together with the victim and holds it there.
    /// </summary>
    [ViewVariables]
    public bool Pinned;

    /// <summary>
    /// The flight is over, but it was not handled yet.
    /// </summary>
    [ViewVariables]
    public bool Landed;

    /// <summary>
    /// The throwing angle was added for the shot and has to go once the bolt is in the air.
    /// </summary>
    [ViewVariables]
    public bool RemoveThrowingAngle;
}
