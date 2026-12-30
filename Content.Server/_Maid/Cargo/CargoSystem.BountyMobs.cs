using Content.Shared.Cargo.Prototypes;
using Content.Shared.Mobs;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    /// <summary>
    /// Mobs that leave with a completed bounty, no matter how deep inside the crate they are:
    /// the counted ones and the dead ones above the needed amount. Only the bounty reward is paid for them.
    /// </summary>
    /// <returns>Null if this is not a crate with a completed bounty that takes extra mobs.</returns>
    public HashSet<EntityUid>? GetBountyMobs(EntityUid container)
    {
        if (!TryGetBountyLabel(container, out _, out var label) ||
            label.AssociatedStationId is not { } station ||
            !TryGetBountyFromId(station, label.Id, out var data) ||
            !_protoMan.TryIndex(data.Value.Bounty, out var bounty) ||
            !bounty.SellExtraMobs ||
            !IsBountyComplete(container, bounty.Entries, out var mobs))
        {
            return null;
        }

        mobs.UnionWith(GetExtraBountyMobs(container, bounty, mobs));
        return mobs;
    }

    private HashSet<EntityUid> GetExtraBountyMobs(EntityUid container, CargoBountyPrototype bounty, HashSet<EntityUid> counted)
    {
        var extra = new HashSet<EntityUid>();
        foreach (var entity in GetBountyEntities(container))
        {
            if (counted.Contains(entity) ||
                !_mobQuery.TryComp(entity, out var state) ||
                state.CurrentState != MobState.Dead)
            {
                continue;
            }

            foreach (var entry in bounty.Entries)
            {
                if (!IsValidBountyEntry(entity, entry))
                    continue;

                extra.Add(entity);
                break;
            }
        }

        return extra;
    }
}
