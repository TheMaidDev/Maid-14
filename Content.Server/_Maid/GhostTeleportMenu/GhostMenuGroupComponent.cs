using Content.Shared._White.Antag;
using Robust.Shared.Prototypes;

namespace Content.Server._Maid.GhostTeleportMenu;

/// <summary>
/// Shows this creature among the antagonists of the ghost teleport menu, but only while a player controls it.
/// </summary>
[RegisterComponent]
public sealed partial class GhostMenuGroupComponent : Component
{
    /// <summary>
    /// Without a group the creature goes by its own name.
    /// </summary>
    [DataField]
    public ProtoId<AntagonistPrototype>? Group;
}
