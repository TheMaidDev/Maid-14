using Robust.Shared.GameStates;

namespace Content.Shared._Maid.Weapons.Crossbow;

/// <summary>
/// A mob carried away by a powered crossbow bolt or pinned to a wall by it. It cannot walk until the bolt is pulled out.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ImpaledComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public EntityUid? Bolt;

    /// <summary>
    /// How often the attempts of the victim to walk away are counted as pulling the bolt out.
    /// A second attempt interrupts the first one, so the key can be pressed many times in a row.
    /// </summary>
    [DataField]
    public TimeSpan EscapeDelay = TimeSpan.FromSeconds(3.5);

    [ViewVariables]
    public TimeSpan NextEscape;
}
