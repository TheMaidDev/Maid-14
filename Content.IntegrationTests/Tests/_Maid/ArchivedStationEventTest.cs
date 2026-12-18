using System.Linq;
using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Server.GameTicking;
using Content.Server.ImmovableRod;
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Server.StationEvents;
using Content.Server.StationEvents.Components;
using Content.Shared.Atmos;
using Content.Shared.EntityTable;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Station.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class ArchivedStationEventTest
{
    private static readonly ProtoId<EntityTablePrototype> CalmEvents = "ArchivedStationEvents";
    private static readonly ProtoId<EntityTablePrototype> BasicEvents = "ArchivedGameRulesTable";

    [TestPrototypes]
    private const string VentTestPrototype = """
- type: entity
  id: TestArchivedPerVentEvent
  parent: BaseGameRule
  components:
  - type: StationEvent
    weight: 0
  - type: VentCrittersRule
    table: !type:AllSelector
      children: []
    perVentEntries:
    - id: MaterialWoodPlank1
      prob: 1
      amount: 1
""";

    [Test]
    public async Task MeteorAnnouncementPrecedesFiveLargeMeteors()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            DummyTicker = false,
            Connected = true,
            InLobby = true,
        });
        var server = pair.Server;
        var entities = server.EntMan;
        var ticker = server.System<GameTicker>();
        var clock = server.ResolveDependency<IGameTiming>();

        await server.WaitAssertion(() =>
        {
            ticker.SetGamePreset("Greenshift");
            ticker.ToggleReady(pair.Player!, true);
            ticker.StartRound();
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));

            Assert.That(ticker.StartGameRule("MaidStationMeteorSwarm", out var rule), Is.True);
            var delay = entities.GetComponent<DelayedStartRuleComponent>(rule);
            Assert.That(delay.RuleStartTime - clock.CurTime, Is.EqualTo(TimeSpan.FromSeconds(30)));
            Assert.That(CountMeteors(), Is.Zero);
            Assert.That(ticker.StartGameRule(rule), Is.True);
        });

        await pair.RunTicksSync(2);
        await server.WaitAssertion(() => Assert.That(CountMeteors(), Is.EqualTo(5)));
        await pair.CleanReturnAsync();

        int CountMeteors()
        {
            return entities.EntityQuery<MetaDataComponent, TransformComponent>()
                .Count(pair => pair.Item1.EntityPrototype?.ID == "MeteorLarge" && pair.Item2.MapID == ticker.DefaultMap);
        }
    }

    [Test]
    public async Task SurvivalCancelsArchivedVentClogBeforeStarting()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var ticker = server.System<GameTicker>();
        await server.WaitAssertion(() =>
        {
            Assert.That(ticker.StartGameRule("RampingStationEventScheduler", out var scheduler), Is.True);
            var rule = ticker.AddGameRule("VentClog");
            Assert.That(server.EntMan.HasComponent<EndedGameRuleComponent>(rule), Is.True);
            ticker.EndGameRule(scheduler);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task VentEventsRollAtEachStationVentAndGuaranteeARatKing()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var station = entities.Spawn(null, MapCoordinates.Nullspace);
            entities.AddComponent<StationDataComponent>(station);
            entities.AddComponent<StationEventEligibleComponent>(station);
            server.System<StationSystem>().AddGridToStation(station, map.Grid.Owner);
            var maps = server.System<SharedMapSystem>();
            var near = new EntityCoordinates(map.Grid, new Vector2(0.5f, 0.5f));
            var far = new EntityCoordinates(map.Grid, new Vector2(30.5f, 0.5f));
            maps.SetTile(map.Grid.Owner, map.Grid.Comp, far, map.Tile.Tile);
            var otherGrid = maps.CreateGridEntity(map.MapId);
            var elsewhere = new EntityCoordinates(otherGrid, new Vector2(100.5f, 0.5f));
            maps.SetTile(otherGrid.Owner, otherGrid.Comp, elsewhere, map.Tile.Tile);

            foreach (var position in new[] { near, far, elsewhere })
            {
                var vent = entities.SpawnAttachedTo(null, position);
                entities.AddComponent<VentCritterSpawnLocationComponent>(vent);
                Assert.That(entities.GetComponent<TransformComponent>(vent).GridUid, Is.EqualTo(position.EntityId));
            }

            var ticker = server.System<GameTicker>();
            Assert.That(ticker.StartGameRule("TestArchivedPerVentEvent"), Is.True);
            var transform = server.System<SharedTransformSystem>();
            var props = entities.EntityQuery<MetaDataComponent, TransformComponent>()
                .Where(pair => pair.Item1.EntityPrototype?.ID == "MaterialWoodPlank1")
                .Select(pair => transform.GetWorldPosition(pair.Item2))
                .ToArray();
            Assert.That(props, Is.EquivalentTo(new[] { near.Position, far.Position }));

            Assert.That(ticker.StartGameRule("MouseMigration"), Is.True);
            var ratKings = entities.EntityQuery<MetaDataComponent, TransformComponent>()
                .Where(pair => pair.Item1.EntityPrototype?.ID == "SpawnPointGhostRatKing")
                .Select(pair => transform.GetWorldPosition(pair.Item2))
                .ToArray();
            Assert.That(ratKings, Is.Not.Empty);
            Assert.That(ratKings.All(position => position == near.Position || position == far.Position), Is.True);
            entities.DeleteEntity(station);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ClassicEventsUseArchivedTimingAndSharedPools()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var events = server.System<EventManagerSystem>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();

        await server.WaitAssertion(() =>
        {
            foreach (var scheduler in new[] { "ArchivedStationEventScheduler", "DynamicStationEventScheduler" })
            {
                var uid = server.EntMan.SpawnEntity(scheduler, MapCoordinates.Nullspace);
                var settings = server.EntMan.GetComponent<BasicStationEventSchedulerComponent>(uid);
                Assert.That(settings.MinimumTimeUntilFirstEvent, Is.EqualTo(300));
                Assert.That(settings.FirstEventVariance, Is.Zero);
                Assert.That(settings.MinMaxEventTiming.Min, Is.EqualTo(300));
                Assert.That(settings.MinMaxEventTiming.Max, Is.EqualTo(1500));
                server.EntMan.DeleteEntity(uid);
            }

            Assert.That(Available(19, 60), Does.Not.Contain("ImmovableRodSpawn"));
            Assert.That(Available(20, 44), Does.Not.Contain("ImmovableRodSpawn"));
            Assert.That(Available(20, 45), Does.Contain("ImmovableRodSpawn"));
            Assert.That(Available(24, 60), Does.Not.Contain("BureaucraticError"));
            Assert.That(Available(25, 4), Does.Not.Contain("BureaucraticError"));
            Assert.That(Available(25, 5), Does.Contain("BureaucraticError"));

            var eligible = events.AvailableEvents(playerCountOverride: 35, currentTimeOverride: TimeSpan.FromMinutes(45));
            foreach (var id in new[] { CalmEvents, BasicEvents })
            {
                Assert.That(events.TryBuildLimitedEvents(prototypes.Index(id).Table, eligible, out var pool), Is.True);
                Assert.That(pool.Keys.Select(proto => proto.ID), Has.None.EqualTo("ClericalError"));
                Assert.That(pool.Keys.Select(proto => proto.ID), Has.None.EqualTo("IonStorm"));
                Assert.That(pool.Keys.Select(proto => proto.ID), Has.None.EqualTo("MimicVendorRule"));
                Assert.That(pool.Keys.Any(proto => proto.ID == "DragonSpawn"), Is.EqualTo(id == BasicEvents));
                var rod = pool.Single(entry => entry.Key.ID == "ImmovableRodSpawn").Value;
                var error = pool.Single(entry => entry.Key.ID == "BureaucraticError").Value;
                Assert.That(rod.Weight, Is.EqualTo(1));
                Assert.That(rod.ReoccurrenceDelay, Is.EqualTo(30));
                Assert.That(error.Weight, Is.EqualTo(5));
                Assert.That(pool.Keys.Any(proto => proto.ID == "MouseMigration"), Is.True);
                Assert.That(pool.Keys.Any(proto => proto.ID == "KingRatMigration"), Is.False);
            }
        });

        await pair.CleanReturnAsync();

        string[] Available(int players, int minutes)
        {
            return events.AvailableEvents(playerCountOverride: players, currentTimeOverride: TimeSpan.FromMinutes(minutes))
                .Keys.Select(prototype => prototype.ID).ToArray();
        }
    }

    [Test]
    public async Task EventLaunchesClassicRodThroughStation()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;

        await server.WaitAssertion(() =>
        {
            server.System<AtmosphereSystem>().SetMapAtmosphere(map.MapUid, false, GasMixture.SpaceGas);
            var station = entities.Spawn(null, MapCoordinates.Nullspace);
            entities.AddComponent<StationDataComponent>(station);
            entities.AddComponent<StationEventEligibleComponent>(station);
            server.System<StationSystem>().AddGridToStation(station, map.Grid.Owner);

            var ticker = server.System<GameTicker>();
            Assert.That(ticker.StartGameRule("ImmovableRodSpawn"), Is.True);
            var rods = entities.EntityQueryEnumerator<ImmovableRodComponent>();
            Assert.That(rods.MoveNext(out var rod, out var component), Is.True);
            Assert.That(entities.GetComponent<MetaDataComponent>(rod).EntityPrototype!.ID,
                Is.EqualTo("MaidStationImmovableRod"));
            Assert.That(component!.DestroyTiles, Is.False);

            var transform = server.System<SharedTransformSystem>();
            var velocity = server.System<SharedPhysicsSystem>().GetMapLinearVelocity(rod);
            Assert.That(velocity.Length(), Is.InRange(10f, 35f));
            Assert.That(transform.GetMapCoordinates(rod).MapId, Is.EqualTo(map.MapId));
            var midpoint = transform.GetWorldPosition(rod) + velocity * 15f;
            Assert.That(Vector2.Distance(midpoint, new Vector2(0.5f, 0.5f)), Is.LessThan(0.1f));
            entities.DeleteEntity(station);
        });

        await pair.CleanReturnAsync();
    }
}
