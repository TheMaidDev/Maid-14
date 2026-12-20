using Content.Server.Decals;
using Content.Server.Shuttles.Events;
using Content.Shared.Decals;

namespace Content.Server._Maid.Shuttles;

/// <summary>
///     When a shuttle arrives on a planet, the biome flattens the ground under it but keeps the decals
///     (grass, flowers, rocks) that were already loaded there, and they are drawn over the shuttle floor.
///     Removes the planet decals under the arrived shuttle.
/// </summary>
public sealed class ShuttleFlattenDecalsSystem : EntitySystem
{
    [Dependency] private readonly DecalSystem _decals = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ShuttleFlattenEvent>(OnShuttleFlatten);
    }

    private void OnShuttleFlatten(ref ShuttleFlattenEvent ev)
    {
        if (!TryComp<DecalGridComponent>(ev.MapUid, out var decalGrid))
            return;

        foreach (var aabb in ev.AABBs)
        {
            foreach (var (id, _) in _decals.GetDecalsIntersecting(ev.MapUid, aabb, decalGrid))
            {
                _decals.RemoveDecal(ev.MapUid, id, decalGrid);
            }
        }
    }
}
