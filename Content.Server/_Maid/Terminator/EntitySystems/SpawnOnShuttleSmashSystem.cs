using Content.Server._Maid.Shuttles;
using Content.Server._Maid.Terminator.Components;

namespace Content.Server._Maid.Terminator.EntitySystems;

public sealed class SpawnOnShuttleSmashSystem : EntitySystem
{
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpawnOnShuttleSmashComponent, ShuttleSmashEvent>(OnShuttleSmash);
    }

    private void OnShuttleSmash(Entity<SpawnOnShuttleSmashComponent> ent, ref ShuttleSmashEvent args)
    {
        // Map coordinates: the spawned entity lands on the shuttle floor if the shuttle is there.
        Spawn(ent.Comp.Prototype, _transform.GetMapCoordinates(ent));

        if (ent.Comp.SkipSpawnOnGib)
            RemComp<SpawnOnGibComponent>(ent);
    }
}
