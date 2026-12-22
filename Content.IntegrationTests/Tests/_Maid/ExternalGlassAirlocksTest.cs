using System.Collections.Generic;
using System.Numerics;
using Content.Server.Atmos.Components;
using Content.Shared.Damage;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class ExternalGlassAirlocksTest
{
    /// <summary>
    /// Lasers fly through the glass airlocks inside the station, but not through the solid, external and docking ones.
    /// </summary>
    [Test]
    public async Task ExternalGlassAirlocksStopLasers()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        var airlocks = new Dictionary<string, bool>
        {
            ["AirlockGlass"] = true,
            ["Airlock"] = false,
            ["AirlockExternalGlass"] = false,
            ["AirlockExternalGlassLocked"] = false,
            ["AirlockGlassShuttle"] = false,
            ["AirlockGlassShuttleSyndicate"] = false,
        };
        var targets = new Dictionary<string, EntityUid>();

        await server.WaitPost(() =>
        {
            foreach (var airlock in airlocks.Keys)
            {
                var start = map.MapCoords.Offset(new Vector2(0f, 5f * targets.Count));
                entMan.SpawnEntity(airlock, start.Offset(new Vector2(1.5f, 0f)));

                var target = entMan.SpawnEntity("MobHuman", start.Offset(new Vector2(3f, 0f)));
                // The test map has no air, and vacuum burns too
                entMan.RemoveComponent<BarotraumaComponent>(target);
                targets[airlock] = target;

                var laser = entMan.SpawnEntity("BulletTrailLaser", start);
                server.System<SharedGunSystem>().ShootProjectile(laser, Vector2.UnitX, Vector2.Zero, null);
            }
        });

        await server.WaitRunTicks(60);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var (airlock, passes) in airlocks)
                {
                    var damage = entMan.GetComponent<DamageableComponent>(targets[airlock]).Damage.DamageDict;
                    Assert.That(damage.GetValueOrDefault("Heat") > 0, Is.EqualTo(passes), airlock);
                }
            });
        });

        await pair.CleanReturnAsync();
    }
}
