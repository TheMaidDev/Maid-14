using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Maid.Medical;

/// <summary>
/// Once emagged, this defibrillator can also shock people who are alive and well.
/// </summary>
[RegisterComponent]
public sealed partial class EmaggableDefibrillatorComponent : Component
{
    /// <summary>
    /// Shock damage dealt to a living target. Doesn't affect regular defibrillation.
    /// </summary>
    [DataField]
    public int Damage = 20;
}

[Serializable, NetSerializable]
public sealed partial class EmaggedDefibrillatorZapDoAfterEvent : SimpleDoAfterEvent;
