using Content.Shared.Construction;
using Content.Shared.Tag;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;

namespace Content.Server._Maid.Construction;

/// <summary>
/// Adds a tag to the entity being built, so that it can be recognised as an ingredient.
/// </summary>
[UsedImplicitly, DataDefinition]
public sealed partial class AddTag : IGraphAction
{
    [DataField(required: true)]
    public ProtoId<TagPrototype> Tag;

    public void PerformAction(EntityUid uid, EntityUid? userUid, IEntityManager entityManager)
    {
        entityManager.System<TagSystem>().AddTag(uid, Tag);
    }
}
