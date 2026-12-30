#nullable enable
using System.Numerics;
using Content.Server._Maid.Salvage;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Polymorph.Systems;
using Content.Server.Salvage.Expeditions;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage;
using Content.Shared.Mobs.Systems;
using Content.Shared.Polymorph;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
/// Creatures that appear on a scorching expedition planet survive its air, but not fire.
/// </summary>
[TestFixture]
public sealed class ExpeditionHeatProtectionTest
{
    private const string Carp = "MobCarpDungeon";
    private const string Xeno = "CMMobXenoDrone";
    private const string Dragon = "MobDragonDungeon";
    private const string Bullet = "BulletRifleIncendiary";

    private const float HighTemperature = 423.15f;
    private const float ExtremeHeat = 1273.15f;

    /// <summary>Enough for an unprotected carp and drone to die at <see cref="ExtremeHeat"/>.</summary>
    private const float Seconds = 45f;

    [Test]
    public async Task HotPlanetDoesNotKillItsFauna()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var mobState = entMan.System<MobStateSystem>();

        EntityUid carp = default, xeno = default, dragon = default, otherCarp = default, otherXeno = default, taken = default;
        EntityUid planet = default, ordinary = default, range = default, shot = default;

        await server.WaitPost(() =>
        {
            planet = CreatePlanet(entMan, server.ResolveDependency<ITileDefinitionManager>(), ExtremeHeat, true);
            ordinary = CreatePlanet(entMan, server.ResolveDependency<ITileDefinitionManager>(), ExtremeHeat, false);
            range = CreatePlanet(entMan, server.ResolveDependency<ITileDefinitionManager>(), ExtremeHeat, true);

            carp = Spawn(entMan, Carp, planet, 0);
            xeno = Spawn(entMan, Xeno, planet, 3);
            dragon = Spawn(entMan, Dragon, planet, 6);
            otherCarp = Spawn(entMan, Carp, ordinary, 0);
            otherXeno = Spawn(entMan, Xeno, ordinary, 3);

            // A creature that players took away from the expedition.
            taken = Spawn(entMan, Carp, planet, 9);
            Assert.That(entMan.HasComponent<ExpeditionHeatProtectionComponent>(taken));
            entMan.System<SharedTransformSystem>().SetCoordinates(taken, new EntityCoordinates(ordinary, 9.5f, 0.5f));
        });

        await pair.RunSeconds(Seconds);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(GetHeat(entMan, carp), Is.Zero, "The planet's air hurt a carp that lives there");
                Assert.That(GetHeat(entMan, xeno), Is.Zero, "The planet's air hurt a xeno that lives there");
                Assert.That(GetHeat(entMan, dragon), Is.Zero, "The planet's air hurt a dragon that lives there");
                Assert.That(mobState.IsDead(otherCarp), "Heat must stay deadly outside of expeditions");
                Assert.That(mobState.IsDead(otherXeno), "Heat must stay deadly outside of expeditions");
                Assert.That(mobState.IsDead(taken), "The protection must not work once the creature leaves the expedition");
            });

            var flammable = entMan.System<FlammableSystem>();
            flammable.AdjustFireStacks(carp, 5f, ignite: true);

            // Napalm only soaks the target, it still has to be lit.
            entMan.System<ReactiveSystem>().DoEntityReaction(xeno, new Solution("Napalm", 20), ReactionMethod.Touch);
            Assert.That(entMan.GetComponent<FlammableComponent>(xeno).FireStacks, Is.GreaterThan(1f));
            flammable.Ignite(xeno, xeno);

            shot = Spawn(entMan, Xeno, range, 5);
            Assert.That(entMan.HasComponent<ExpeditionHeatProtectionComponent>(shot));
            var bullet = Spawn(entMan, Bullet, range, 3);
            entMan.System<GunSystem>().ShootProjectile(bullet, Vector2.UnitX, Vector2.Zero, null);
        });

        // Long enough for the bullet to hit, but not for the fire to burn the target.
        await pair.RunTicksSync(5);

        var bulletHeat = 0f;
        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<FlammableComponent>(shot).OnFire, "An incendiary bullet must ignite a protected xeno");
            bulletHeat = GetHeat(entMan, shot);
        });

        await pair.RunSeconds(5f);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(GetHeat(entMan, carp), Is.GreaterThan(5f), "Fire must still hurt a protected carp");
                Assert.That(GetHeat(entMan, xeno), Is.GreaterThan(5f), "Napalm must still burn a protected xeno");
                Assert.That(GetHeat(entMan, shot), Is.GreaterThan(bulletHeat), "The fire of an incendiary bullet must still burn a protected xeno");
            });

            entMan.DeleteEntity(planet);
            entMan.DeleteEntity(ordinary);
            entMan.DeleteEntity(range);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OnlyCreaturesBelowTheirLimitAreProtected()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var tiles = server.ResolveDependency<ITileDefinitionManager>();
            var hot = CreatePlanet(entMan, tiles, HighTemperature, true);
            var warm = CreatePlanet(entMan, tiles, 323.15f, true);
            var scorching = CreatePlanet(entMan, tiles, ExtremeHeat, true);

            Assert.Multiple(() =>
            {
                Assert.That(IsProtected(Spawn(entMan, Carp, hot, 0)), "150 C is above the limit of a carp");
                Assert.That(IsProtected(Spawn(entMan, Xeno, hot, 3)), "150 C is above the limit of a xeno");
                Assert.That(IsProtected(Spawn(entMan, Dragon, hot, 6)), Is.False, "A dragon can stand 150 C by itself");
                Assert.That(IsProtected(Spawn(entMan, Dragon, scorching, 0)), "1000 C is above the limit of a dragon");
                Assert.That(IsProtected(Spawn(entMan, Carp, warm, 0)), Is.False, "A carp can stand 50 C by itself");
            });

            // Whoever flies in from elsewhere gets nothing.
            var visitor = Spawn(entMan, Carp, warm, 3);
            entMan.System<SharedTransformSystem>().SetCoordinates(visitor, new EntityCoordinates(hot, 9.5f, 0.5f));
            Assert.That(IsProtected(visitor), Is.False, "Visitors must not be protected");

            // A player who got turned into a carp feels the real heat, a local carp does not.
            var heat = entMan.System<ExpeditionHeatProtectionSystem>();
            var human = Spawn(entMan, "MobHuman", warm, 6);
            entMan.System<SharedTransformSystem>().SetCoordinates(human, new EntityCoordinates(hot, 10.5f, 0.5f));
            var polymorphed = entMan.System<PolymorphSystem>().PolymorphEntity(human, new PolymorphConfiguration { Entity = Carp });
            Assert.That(polymorphed, Is.Not.Null);
            Assert.That(heat.GetAirTemperature(polymorphed!.Value, HighTemperature, hot), Is.EqualTo(HighTemperature));
            Assert.That(heat.GetAirTemperature(Spawn(entMan, Carp, hot, 1), HighTemperature, hot), Is.LessThan(HighTemperature));

            entMan.DeleteEntity(hot);
            entMan.DeleteEntity(warm);
            entMan.DeleteEntity(scorching);
        });

        await pair.CleanReturnAsync();

        bool IsProtected(EntityUid uid) => entMan.HasComponent<ExpeditionHeatProtectionComponent>(uid);
    }

    private static EntityUid CreatePlanet(IEntityManager entMan, ITileDefinitionManager tiles, float temperature, bool expedition)
    {
        var maps = entMan.System<SharedMapSystem>();
        var planet = maps.CreateMap(out _);
        var grid = entMan.EnsureComponent<MapGridComponent>(planet);
        var floor = new Tile(tiles["Plating"].TileId);

        for (var x = -1; x <= 11; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                maps.SetTile(planet, grid, new Vector2i(x, y), floor);
            }
        }

        var moles = new float[Atmospherics.AdjustedNumberOfGases];
        moles[(int) Gas.Oxygen] = 21.824779f;
        moles[(int) Gas.Nitrogen] = 82.10312f;
        entMan.System<AtmosphereSystem>().SetMapAtmosphere(planet, false, new GasMixture(moles, temperature));

        if (expedition)
        {
            // Without an end time the expedition would be over right away.
            var component = entMan.AddComponent<SalvageExpeditionComponent>(planet);
            component.EndTime = TimeSpan.FromHours(5);
        }

        return planet;
    }

    private static EntityUid Spawn(IEntityManager entMan, string proto, EntityUid planet, int x)
    {
        return entMan.SpawnAtPosition(proto, new EntityCoordinates(planet, new Vector2(x + 0.5f, 0.5f)));
    }

    private static float GetHeat(IEntityManager entMan, EntityUid uid)
    {
        var damage = entMan.GetComponent<DamageableComponent>(uid).Damage.DamageDict;
        return damage.TryGetValue("Heat", out var heat) ? heat.Float() : 0f;
    }
}
