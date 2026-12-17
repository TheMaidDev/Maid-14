using System.Numerics;
using Content.Server._Maid.BloodCult;
using Content.Shared._Maid.BloodCult;
using Content.Shared.Body.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Stealth.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class BloodCultRuneTest
{
    private static readonly EntProtoId Rune = "TeleportRune";

    [Test]
    public async Task CultistDrawsNamedRunesMovesCargoAndErasesWithDagger()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap(tile: "CultFloor");
        var scribing = server.System<CultRuneScribingSystem>();
        var teleport = server.System<CultTeleportRuneSystem>();
        var transform = server.System<SharedTransformSystem>();
        var blood = server.System<SharedBloodstreamSystem>();
        var tickRate = server.ResolveDependency<IGameTiming>().TickRate;
        var entrance = new EntityCoordinates(map.Grid, new Vector2(0.5f, 0.5f));
        var exit = new EntityCoordinates(map.Grid, new Vector2(4.5f, 0.5f));
        var user = EntityUid.Invalid;
        var dagger = EntityUid.Invalid;
        var originRune = EntityUid.Invalid;
        var exitRune = EntityUid.Invalid;

        await server.WaitAssertion(() =>
        {
            server.System<SharedMapSystem>().SetTile(map.Grid.Owner, map.Grid.Comp, exit, map.Tile.Tile);
            user = entities.SpawnAtPosition("MobHuman", entrance);
            dagger = entities.SpawnAtPosition("RitualDagger", entrance);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(user, dagger), Is.True);
            Assert.That(scribing.TryDraw(user, dagger, Rune, "Entrance"), Is.False);
            entities.AddComponent<BloodCultistComponent>(user);
            Assert.That(scribing.TryDraw(user, dagger, "MobHuman", null), Is.False);
            Assert.That(scribing.TryDraw(user, dagger, Rune, "Entrance"), Is.True);
            Assert.That(FindRune(entities, "Entrance").IsValid(), Is.False);
        });

        await pair.RunTicksSync(tickRate * 5);
        await server.WaitAssertion(() =>
        {
            originRune = FindRune(entities, "Entrance");
            Assert.That(originRune.IsValid(), Is.True);
            Assert.That(blood.GetBloodLevelPercentage(user), Is.LessThan(1f));
            transform.SetCoordinates(user, exit);
            Assert.That(scribing.TryDraw(user, dagger, Rune, "   Very long rune entrance name   "), Is.True);
        });

        await pair.RunTicksSync(tickRate * 5);
        await server.WaitAssertion(() =>
        {
            exitRune = FindRune(entities, "Very long rune ent");
            Assert.That(exitRune.IsValid(), Is.True);
            Assert.That(teleport.TryTeleport(user, originRune, exitRune), Is.False);
            transform.SetCoordinates(user, entrance);
            var parcel = entities.SpawnAtPosition("CultRunicMetal1", entrance);
            var remoteParcel = entities.SpawnAtPosition("CultRunicMetal1", exit);

            Assert.That(teleport.TryTeleport(user, originRune, originRune), Is.False);
            Assert.That(teleport.TryTeleport(user, originRune, remoteParcel), Is.False);
            Assert.That(teleport.TryTeleport(user, originRune, exitRune), Is.True);
            Assert.That(transform.GetWorldPosition(user), Is.EqualTo(transform.GetWorldPosition(exitRune)));
            Assert.That(transform.GetWorldPosition(parcel), Is.EqualTo(transform.GetWorldPosition(exitRune)));
            Assert.That(entities.EntityExists(originRune), Is.True);

            var erase = new InteractUsingEvent(user, dagger, exitRune, exit);
            entities.EventBus.RaiseLocalEvent(exitRune, erase);
            Assert.That(erase.Handled, Is.True);
        });

        await pair.RunTicksSync(tickRate * 4);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.EntityExists(exitRune), Is.False);
            Assert.That(entities.EntityExists(originRune), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RuneAndFloorEmpowerCultistsAndBarrierCanBeToggled()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var empowerment = server.System<CultEmpowermentSystem>();
        var scribing = server.System<CultRuneScribingSystem>();
        var timing = server.ResolveDependency<IGameTiming>();
        var entry = new EntityCoordinates(map.Grid, new Vector2(0.5f, 0.5f));
        var engraved = new EntityCoordinates(map.Grid, new Vector2(4.5f, 0.5f));
        var wardPosition = new EntityCoordinates(map.Grid, new Vector2(8.5f, 0.5f));
        var cultist = EntityUid.Invalid;
        var ally = EntityUid.Invalid;

        await server.WaitAssertion(() =>
        {
            var floor = server.ResolveDependency<ITileDefinitionManager>()["CultFloor"];
            var maps = server.System<SharedMapSystem>();
            maps.SetTile(map.Grid.Owner, map.Grid.Comp, engraved, new Tile(floor.TileId));
            maps.SetTile(map.Grid.Owner, map.Grid.Comp, wardPosition, map.Tile.Tile);
            cultist = entities.SpawnAtPosition("MobHuman", entry);
            ally = entities.SpawnAtPosition("MobHuman", engraved);
            var dagger = entities.SpawnAtPosition("RitualDagger", entry);
            var buffRune = entities.SpawnAtPosition("BuffRune", entry);
            var wardRune = entities.SpawnAtPosition("BarrierRune", wardPosition);

            Assert.That(Activate(cultist, buffRune), Is.False);
            Assert.That(Activate(cultist, wardRune), Is.False);
            entities.AddComponent<BloodCultistComponent>(cultist);
            entities.AddComponent<BloodCultistComponent>(ally);
            Assert.That(Activate(cultist, buffRune), Is.True);
            Assert.That(empowerment.IsEmpowered(cultist), Is.True);
            Assert.That(entities.GetComponent<CultEmpowermentComponent>(cultist).ExpiresAt,
                Is.EqualTo(timing.CurTime + TimeSpan.FromSeconds(60)));
            entities.DeleteEntity(buffRune);

            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(cultist, dagger), Is.True);
            Assert.That(scribing.TryDraw(cultist, dagger, Rune, "Quick rune"), Is.True);

            Assert.That(Activate(ally, wardRune), Is.True);
            Assert.That(entities.EntityExists(wardRune), Is.False);
            var wards = entities.EntityQueryEnumerator<CultBarrierComponent>();
            Assert.That(wards.MoveNext(out var ward, out var barrier), Is.True);
            var physics = entities.GetComponent<PhysicsComponent>(ward);
            Assert.That(physics.CanCollide, Is.True);
            Assert.That(Activate(ally, ward), Is.True);
            Assert.That(barrier!.Active, Is.False);
            Assert.That(physics.CanCollide, Is.False);
            Assert.That(entities.HasComponent<StealthOnMoveComponent>(ward), Is.True);
            Assert.That(Activate(ally, ward), Is.True);
            Assert.That(physics.CanCollide, Is.True);
            Assert.That(entities.HasComponent<StealthComponent>(ward), Is.False);

            var erase = new InteractUsingEvent(cultist, dagger, ward, wardPosition);
            entities.EventBus.RaiseLocalEvent(ward, erase);
            Assert.That(erase.Handled, Is.True);
            Assert.That(entities.EntityExists(ward), Is.False);
        });

        await pair.RunTicksSync(timing.TickRate * 3);
        await server.WaitAssertion(() =>
        {
            Assert.That(FindRune(entities, "Quick rune").IsValid(), Is.True);
            Assert.That(empowerment.IsEmpowered(ally), Is.True);
            server.System<SharedTransformSystem>().SetCoordinates(ally, wardPosition);
        });

        await pair.RunTicksSync(timing.TickRate * 6);
        await server.WaitAssertion(() =>
        {
            Assert.That(empowerment.IsEmpowered(ally), Is.False);
            Assert.That(empowerment.IsEmpowered(cultist), Is.True);
        });
        await pair.CleanReturnAsync();

        bool Activate(EntityUid user, EntityUid target)
        {
            var ev = new ActivateInWorldEvent(user, target, complex: true);
            entities.EventBus.RaiseLocalEvent(target, ev);
            return ev.Handled;
        }
    }

    private static EntityUid FindRune(IEntityManager entities, string label)
    {
        var runes = entities.EntityQueryEnumerator<CultTeleportRuneComponent>();
        while (runes.MoveNext(out var uid, out var rune))
        {
            if (rune.Label == label)
                return uid;
        }

        return EntityUid.Invalid;
    }
}
