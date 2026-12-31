using System.Numerics;
using Content.Shared.Damage;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Maid.Weapons.Crossbow;

/// <summary>
/// A gun that throws metal rods. It has to be drawn by hand before every shot,
/// and a power cell inserted into it makes the rod fly further, hit harder and carry the victim along.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CrossbowComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Drawn;

    [DataField]
    public SoundSpecifier? SoundDraw = new SoundPathSpecifier("/Audio/Weapons/drawbow2.ogg");

    /// <summary>
    /// Stack that can be loaded by clicking with it, one piece at a time.
    /// </summary>
    [DataField]
    public ProtoId<StackPrototype> BoltStack = "MetalRod";

    /// <summary>
    /// Tag of the rods the gun itself accepts.
    /// </summary>
    [DataField]
    public ProtoId<TagPrototype> BoltTag = "RodMetal1";

    [DataField]
    public ProtoId<StackPrototype> CrystalStack = "Telecrystal";

    [DataField]
    public string CellSlot = "cell_slot";

    [DataField]
    public string CrystalSlot = "crystal_slot";

    /// <summary>
    /// Damage dealt by the bolt on top of its own throwing damage.
    /// </summary>
    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    /// <summary>
    /// Extra damage of a fully powered shot. A partial charge gives a proportional part of it.
    /// </summary>
    [DataField(required: true)]
    public DamageSpecifier PoweredDamage = new();

    /// <summary>
    /// Charge taken from the cell by a fully powered shot.
    /// </summary>
    [DataField]
    public float ChargePerShot = 180f;

    /// <summary>
    /// How far an unpowered bolt flies, in tiles.
    /// </summary>
    [DataField]
    public float FlyDistance = 7f;

    /// <summary>
    /// Rotation of the bolt sprite that makes it fly with the tip forward.
    /// </summary>
    [DataField]
    public Angle BoltAngle = Angle.FromDegrees(225);

    /// <summary>
    /// How deep the bolt goes into whatever it hit.
    /// </summary>
    [DataField]
    public Vector2 EmbedOffset = new(0.1f, 0.1f);
}

[Serializable, NetSerializable]
public enum CrossbowVisuals : byte
{
    State,
    Layer,
}

[Serializable, NetSerializable]
public enum CrossbowState : byte
{
    Base,
    Loaded,
    Drawn,
}
