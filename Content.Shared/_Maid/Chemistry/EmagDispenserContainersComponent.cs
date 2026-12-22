using Robust.Shared.Prototypes;

namespace Content.Shared._Maid.Chemistry;

/// <summary>
/// Emagging this dispenser puts extra containers into its storage. They run out like the regular ones.
/// </summary>
[RegisterComponent]
public sealed partial class EmagDispenserContainersComponent : Component
{
    [DataField(required: true)]
    public List<EntProtoId> Containers = new();
}
