using System.Numerics;
using Content.Shared._Maid.BloodCult;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class BloodCultConstructionTest
{
    [Test]
    public async Task CultistBuildsAndDismantlesRunicWall()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CultFloor");
        var tickRate = server.ResolveDependency<IGameTiming>().TickRate;
        var user = EntityUid.Invalid;
        var metal = EntityUid.Invalid;
        var site = new EntityCoordinates(map.Grid, new Vector2(1.5f, 0.5f));

        await server.WaitAssertion(() =>
        {
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, site, map.Tile.Tile);
            user = server.EntMan.SpawnAtPosition("MobHuman", new EntityCoordinates(map.Grid, new Vector2(0.5f, 0.5f)));
            metal = server.EntMan.SpawnAtPosition("CultRunicMetal20", map.GridCoords);
            Assert.That(server.EntMan.GetComponent<StackComponent>(metal).Count, Is.EqualTo(20));
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, metal), Is.True);

            var attempted = new AfterInteractEvent(user, metal, null, site, true);
            server.EntMan.EventBus.RaiseLocalEvent(metal, attempted);
            Assert.That(attempted.Handled, Is.False);

            server.EntMan.AddComponent<BloodCultistComponent>(user);
            var build = new AfterInteractEvent(user, metal, null, site, true);
            server.EntMan.EventBus.RaiseLocalEvent(metal, build);
            Assert.That(build.Handled, Is.True);
        });

        await pair.RunTicksSync(tickRate * 2);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.GetComponent<StackComponent>(metal).Count, Is.EqualTo(19));
            var girder = FindStructure(server.EntMan, "CultGirder");
            Assert.That(girder.IsValid(), Is.True);
            server.EntMan.EventBus.RaiseLocalEvent(girder, new InteractUsingEvent(user, metal, girder, site));
        });

        await pair.RunTicksSync(tickRate * 3);
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            Assert.That(entities.GetComponent<StackComponent>(metal).Count, Is.EqualTo(18));
            var wall = FindStructure(entities, "WallCult");
            Assert.That(wall.IsValid(), Is.True);
            Assert.That(FindStructure(entities, "CultGirder").IsValid(), Is.False);

            var dagger = entities.SpawnAtPosition("RitualDagger", map.GridCoords);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, dagger), Is.True);
            var cut = new AfterInteractUsingEvent(user, dagger, wall, site, true);
            entities.EventBus.RaiseLocalEvent(wall, cut);

            Assert.That(cut.Handled, Is.True);
            Assert.That(entities.EntityExists(wall), Is.False);
            var girder = FindStructure(entities, "CultGirder");
            Assert.That(girder.IsValid(), Is.True);

            cut = new AfterInteractUsingEvent(user, dagger, girder, site, true);
            entities.EventBus.RaiseLocalEvent(girder, cut);

            Assert.That(cut.Handled, Is.True);
            Assert.That(entities.EntityExists(girder), Is.False);
            var recoveredSheet = FindStructure(entities, "CultRunicMetal1");
            Assert.That(recoveredSheet.IsValid(), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    private static EntityUid FindStructure(IEntityManager entities, string prototype)
    {
        var query = entities.EntityQueryEnumerator<MetaDataComponent>();
        while (query.MoveNext(out var uid, out var metadata))
        {
            if (metadata.EntityPrototype?.ID == prototype)
                return uid;
        }

        return EntityUid.Invalid;
    }
}
