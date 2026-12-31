using Robust.Shared.Serialization;

namespace Content.Shared._Maid.Weapons.Prod;

/// <summary>
/// A makeshift stun weapon that has no battery of its own and drains the power cell inserted into it.
/// </summary>
[RegisterComponent]
public sealed partial class ProdComponent : Component
{
    /// <summary>
    /// Charge taken from the cell by every hit.
    /// </summary>
    [DataField]
    public float EnergyPerUse = 72f;
}

[Serializable, NetSerializable]
public enum ProdVisuals : byte
{
    State,
    Layer,
}

[Serializable, NetSerializable]
public enum ProdState : byte
{
    NoCell,
    Off,
    On,
}
