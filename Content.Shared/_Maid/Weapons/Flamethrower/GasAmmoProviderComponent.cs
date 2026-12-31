using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Maid.Weapons.Flamethrower;

/// <summary>
/// Makes a gun shoot portions of gas taken from the tank inserted into it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GasAmmoProviderComponent : AmmoProviderComponent
{
    /// <summary>
    /// Has to have a <c>GasProjectile</c> component to carry the gas.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Prototype;

    [DataField]
    public string TankSlot = "gas_tank";

    /// <summary>
    /// How many moles one shot takes out of the tank.
    /// </summary>
    [DataField(required: true)]
    public float GasUsage;

    /// <summary>
    /// How many times more gas leaves the nozzle than the tank loses. Tanks hold far less gas than a proper flame needs.
    /// </summary>
    [DataField]
    public float GasMultiplier = 1f;

    [ViewVariables, AutoNetworkedField]
    public int Shots;

    /// <summary>
    /// Pressure in the tank for the examine text, kPa.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public float Pressure;
}
