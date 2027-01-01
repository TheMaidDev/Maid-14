using Content.Server.Cargo.Components;
using Content.Shared.Mobs;

namespace Content.Server.Cargo.Systems;

public sealed partial class CargoSystem
{
    /// <summary>
    /// Dead mobs that leave with a completed bounty, no matter how many of them there are and how deep inside the crate they lie.
    /// Only the bounty reward is paid for them.
    /// </summary>
    /// <remarks>
    /// Several labels can be printed for one bounty, but only the first crate sold gets the reward.
    /// The others would sell the corpses at their own price, so they get no exception.
    /// </remarks>
    /// <returns>Null if this is not a crate with a completed bounty for dead mobs, or its bounty was already paid in this sale.</returns>
    public HashSet<EntityUid>? GetBountyMobs(EntityUid container)
    {
        if (!TryGetBountyLabel(container, out _, out var label) ||
            label.AssociatedStationId is not { } station ||
            !TryComp<StationCargoBountyDatabaseComponent>(station, out var database) ||
            database.CheckedBounties.Contains(label.Id) ||
            !TryGetBountyFromId(station, label.Id, out var data, database) ||
            !_protoMan.TryIndex(data.Value.Bounty, out var bounty) ||
            !IsBountyComplete(container, bounty))
        {
            return null;
        }

        HashSet<EntityUid>? mobs = null;
        foreach (var entry in bounty.Entries)
        {
            if (!entry.DeadOnly)
                continue;

            mobs ??= new HashSet<EntityUid>();
            foreach (var entity in GetBountyEntities(container))
            {
                if (IsValidBountyEntry(entity, entry))
                    mobs.Add(entity);
            }
        }

        return mobs;
    }

    private bool IsDeadBountyMob(EntityUid uid)
    {
        return _mobQuery.TryComp(uid, out var state) && state.CurrentState == MobState.Dead;
    }
}
