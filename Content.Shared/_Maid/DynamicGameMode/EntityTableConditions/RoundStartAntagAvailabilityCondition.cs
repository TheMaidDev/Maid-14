using Content.Shared.EntityTable;
using Content.Shared.EntityTable.Conditions;
using Content.Shared.EntityTable.EntitySelectors;
using Robust.Shared.Prototypes;

namespace Content.Shared._Maid.DynamicGameMode.EntityTableConditions;

/// <summary>
/// Excludes round-start threats that cannot select a player from the ready crew.
/// </summary>
public sealed partial class RoundStartAntagAvailabilityCondition : EntityTableCondition
{
    public const string ContextKey = "RoundStartAntagAvailability";

    protected override bool EvaluateImplementation(EntityTableSelector root,
        IEntityManager entMan,
        IPrototypeManager proto,
        EntityTableContext ctx)
    {
        return !ctx.TryGetData<Func<EntProtoId, bool>>(ContextKey, out var canSelect)
            || root is EntSelector selector && canSelect(selector.Id);
    }
}

