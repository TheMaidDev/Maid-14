namespace Content.Server._Maid.NPC;

/// <summary>
/// Raised once per hostile target search (<c>NearbyHostilesQuery</c>) of an NPC,
/// directed at the searching NPC and then broadcast.
/// Handlers may modify candidates in <see cref="Targets"/>.
/// The set is pooled: do not keep a reference to it after the handler returns.
/// </summary>
[ByRefEvent]
public readonly record struct MaidNpcSearchTargetsEvent(EntityUid Searcher, HashSet<EntityUid> Targets);
