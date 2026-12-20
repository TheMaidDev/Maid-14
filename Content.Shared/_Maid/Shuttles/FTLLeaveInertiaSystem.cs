using Content.Shared.Shuttles.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared._Maid.Shuttles;

/// <summary>
/// Anything that leaves a shuttle while it is in FTL loses the shuttle's velocity and keeps only its own,
/// so the shuttle instantly leaves it behind, like in the old build.
/// The engine preserves map velocity on parent change, which made bodies fly along with the shuttle.
/// </summary>
public sealed class FTLLeaveInertiaSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;

    private EntityQuery<FTLMapComponent> _ftlMapQuery;
    private EntityQuery<MapGridComponent> _gridQuery;
    private EntityQuery<PhysicsComponent> _physicsQuery;

    public override void Initialize()
    {
        base.Initialize();

        _ftlMapQuery = GetEntityQuery<FTLMapComponent>();
        _gridQuery = GetEntityQuery<MapGridComponent>();
        _physicsQuery = GetEntityQuery<PhysicsComponent>();

        // Raised after the engine has already carried the velocity over to the new parent.
        SubscribeLocalEvent<EntParentChangedMessage>(OnParentChanged);
    }

    private void OnParentChanged(ref EntParentChangedMessage args)
    {
        // Velocities from server state are already correct.
        if (_timing.ApplyingState)
            return;

        if (args.OldParent is not { } oldParent
            || !_ftlMapQuery.HasComp(args.Transform.ParentUid)
            || !_gridQuery.HasComp(oldParent)
            || !_physicsQuery.TryComp(oldParent, out var shuttleBody)
            || !_physicsQuery.TryComp(args.Entity, out var body))
            return;

        // Same eligibility as the engine's velocity transfer: only bodies that actually got the shuttle's velocity.
        if (body.LifeStage != ComponentLifeStage.Running
            || body.BodyType == BodyType.Static
            || !body.CanCollide)
            return;

        _physics.SetLinearVelocity(args.Entity, body.LinearVelocity - shuttleBody.LinearVelocity, body: body);
    }
}
