using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._Maid.GhostTeleportMenu;

/// <summary>
/// Shows this robot among the silicons of the ghost teleport menu while a player controls it.
/// </summary>
[RegisterComponent]
public sealed partial class GhostMenuSiliconComponent : Component
{
    /// <summary>
    /// Shown instead of the common name of all silicons.
    /// </summary>
    [DataField]
    public ProtoId<JobPrototype>? Job;
}
