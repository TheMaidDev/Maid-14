using System.Numerics;
using Content.Server.GameTicking.Rules.Components;
using Content.Server.StationEvents;
using Content.Server.StationEvents.Events;
using Content.Shared.GameTicking.Components;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Maid.StationEvents;

[RegisterComponent, Access(typeof(ArchivedMeteorSwarmSystem))]
public sealed partial class ArchivedMeteorSwarmComponent : Component
{
    public int WavesRemaining;
    public TimeSpan NextWave;
}

public sealed class ArchivedMeteorSwarmSystem : StationEventSystem<ArchivedMeteorSwarmComponent>
{
    private static readonly EntProtoId Meteor = "MeteorLarge";

    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly RampingStationEventSchedulerSystem _ramping = default!;

    protected override void Started(EntityUid uid, ArchivedMeteorSwarmComponent component, GameRuleComponent gameRule, GameRuleStartedEvent args)
    {
        base.Started(uid, component, gameRule, args);
        var severity = _ramping.GetActiveSeverityModifier();
        component.WavesRemaining = (int) (RobustRandom.Next(3, 8) * MathF.Sqrt(severity));
        component.NextWave = Timing.CurTime;
    }

    protected override void ActiveTick(EntityUid uid, ArchivedMeteorSwarmComponent component, GameRuleComponent gameRule, float frameTime)
    {
        if (component.WavesRemaining <= 0)
        {
            ForceEndSelf(uid, gameRule);
            return;
        }

        if (Timing.CurTime < component.NextWave)
            return;

        var map = GameTicker.DefaultMap;
        Box2? area = null;
        foreach (var grid in _map.GetAllGrids(map))
        {
            var bounds = _physics.GetWorldAABB(grid.Owner);
            area = area?.Union(bounds) ?? bounds;
        }

        if (area is not { } playableArea)
        {
            ForceEndSelf(uid, gameRule);
            return;
        }

        var center = playableArea.Center;
        var minDistance = (playableArea.TopRight - center).Length() + 50f;
        for (var i = 0; i < 5; i++)
        {
            var inward = RobustRandom.NextAngle().ToVec();
            var distance = minDistance + RobustRandom.NextFloat() * 100f;
            var meteor = Spawn(Meteor, new MapCoordinates(center - inward * distance, map));
            var body = Comp<PhysicsComponent>(meteor);
            _physics.ApplyLinearImpulse(meteor, inward * (10f * body.Mass), body: body);
            _physics.ApplyAngularImpulse(meteor, body.Mass * RobustRandom.NextFloat(-0.25f, 0.25f), body: body);
        }

        component.WavesRemaining--;
        var severity = _ramping.GetActiveSeverityModifier();
        component.NextWave = Timing.CurTime + TimeSpan.FromSeconds(10f + 50f * RobustRandom.NextFloat() / severity);
    }
}
