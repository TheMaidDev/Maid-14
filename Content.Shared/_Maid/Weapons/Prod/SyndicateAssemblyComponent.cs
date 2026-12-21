using Content.Shared.Stacks;
using Robust.Shared.Prototypes;

namespace Content.Shared._Maid.Weapons.Prod;

/// <summary>
/// Only traitors and syndicate operatives know what to do with a telecrystal while assembling this.
/// </summary>
[RegisterComponent]
public sealed partial class SyndicateAssemblyComponent : Component
{
    [DataField]
    public ProtoId<StackPrototype> Material = "Telecrystal";
}
