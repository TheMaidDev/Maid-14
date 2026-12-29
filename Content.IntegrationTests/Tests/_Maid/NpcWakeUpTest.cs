#nullable enable
using System.Linq;
using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Ghost;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.Atmos;
using Content.Shared.Damage;
using Content.Shared.Ghost;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Network;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
/// A creature must act on its own again after a player or an admin leaves its body, no matter how they left it.
/// </summary>
[TestFixture]
public sealed class NpcWakeUpTest
{
    private const string Spider = "MobGiantSpiderAngry";

    [Test]
    public async Task CreatureWakesUpWhenPlayerLeaves()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            Connected = true,
        });
        var server = pair.Server;
        var client = pair.Client;
        var entMan = server.EntMan;
        var minds = entMan.System<SharedMindSystem>();
        var maps = entMan.System<SharedMapSystem>();
        var ghosts = entMan.System<GhostSystem>();
        var console = client.ResolveDependency<IConsoleHost>();
        var map = await pair.CreateTestMap();
        var user = server.PlayerMan.Sessions.Single().UserId;

        await server.WaitPost(() =>
        {
            var moles = new float[Atmospherics.AdjustedNumberOfGases];
            moles[(int) Gas.Oxygen] = 21.8f;
            moles[(int) Gas.Nitrogen] = 82.1f;
            entMan.System<AtmosphereSystem>().SetMapAtmosphere(map.MapUid, false, new GasMixture(moles, Atmospherics.T20C));
        });

        async Task<EntityUid> Spawn(string id, int place, float offset = 0f)
        {
            EntityUid uid = default;
            var x = place * 50;
            await server.WaitPost(() =>
            {
                for (var i = -3; i <= 3; i++)
                {
                    for (var j = -3; j <= 3; j++)
                    {
                        maps.SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x + i, j), map.Tile.Tile);
                    }
                }

                uid = entMan.SpawnEntity(id, new EntityCoordinates(map.Grid.Owner, new Vector2(x + 0.5f + offset, 0.5f)));
            });
            await pair.RunTicksSync(5);
            return uid;
        }

        async Task Control(EntityUid uid)
        {
            await server.WaitPost(() => minds.ControlMob(user, uid));
            await pair.RunTicksSync(10);
            Assert.That(server.PlayerMan.Sessions.Single().AttachedEntity, Is.EqualTo(uid));
        }

        async Task AdminGhost()
        {
            await client.WaitPost(() => console.ExecuteCommand("aghost"));
            await pair.RunTicksSync(10);
        }

        // The same thing the "ghost" command does, the command itself needs a running round.
        async Task Ghost()
        {
            await server.WaitPost(() => Assert.That(ghosts.OnGhostAttempt(minds.GetMind(user)!.Value, true, true)));
            await pair.RunTicksSync(10);
            Assert.That(IsGhost());
        }

        bool Awake(EntityUid uid) => entMan.HasComponent<ActiveNPCComponent>(uid);
        bool IsGhost() => entMan.HasComponent<GhostComponent>(server.PlayerMan.Sessions.Single().AttachedEntity);

        void Check(string step, EntityUid uid, bool awake)
        {
            TestContext.Out.WriteLine($"{step}: awake {Awake(uid)}, expected {awake}");
            Assert.That(Awake(uid), Is.EqualTo(awake), step);
        }

        // A player leaves for good.
        var left = await Spawn(Spider, 0);
        // A player takes the ghost role and leaves.
        var role = await Spawn(Spider, 1);
        // An admin leaves through the admin ghost, returns, and then moves to another creature.
        var visited = await Spawn(Spider, 2);
        var next = await Spawn(Spider, 3);
        // A player leaves a dead body.
        var dead = await Spawn(Spider, 4);
        // A player loses the connection.
        var lost = await Spawn(Spider, 5);

        await Assert.MultipleAsync(async () =>
        {
            Check("untouched", left, true);
            await Control(left);
            Check("controlled", left, false);
            await Ghost();
            Check("left with ghost", left, true);

            await server.WaitPost(() =>
            {
                var id = entMan.GetComponent<GhostRoleComponent>(role).Identifier;
                Assert.That(entMan.System<GhostRoleSystem>().Takeover(server.PlayerMan.Sessions.Single(), id));
            });
            await pair.RunTicksSync(10);
            Check("ghost role taken", role, false);
            await Ghost();
            Check("ghost role left with ghost", role, true);

            await Control(visited);
            Check("controlled by admin", visited, false);
            await AdminGhost();
            Assert.That(IsGhost());
            Check("left with aghost", visited, true);
            await AdminGhost();
            Assert.That(server.PlayerMan.Sessions.Single().AttachedEntity, Is.EqualTo(visited));
            Check("returned from aghost", visited, false);
            await AdminGhost();
            await Control(next);
            Check("aghost moved to another creature", visited, true);
            Check("the other creature", next, false);

            await Control(dead);
            Check("creature left for another one", next, true);
            await server.WaitPost(() => entMan.System<MobStateSystem>().ChangeMobState(dead, MobState.Dead));
            await Ghost();
            Check("dead body", dead, false);

            await Control(lost);
            await client.WaitPost(() => client.ResolveDependency<IClientNetManager>().ClientDisconnect("Test"));
            await pair.RunTicksSync(10);
            Check("connection lost", lost, true);
        });

        // Awake is not enough, the creature has to attack again.
        var victim = await Spawn("MobHuman", 5, 1f);
        await pair.RunSeconds(10f);
        await server.WaitAssertion(() =>
        {
            entMan.GetComponent<DamageableComponent>(victim).Damage.DamageDict.TryGetValue("Piercing", out var damage);
            TestContext.Out.WriteLine($"victim next to the abandoned creature: {damage}");
            Assert.That(damage.Float(), Is.GreaterThan(0f), "an abandoned creature must attack");
        });

        await pair.CleanReturnAsync();
    }
}
