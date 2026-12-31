#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client.DamageState;
using Content.Server.NPC.HTN;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
/// A player who presses the movement keys in crit or after death must not make the creature look alive.
/// </summary>
[TestFixture]
public sealed class CritSpriteMovementTest
{
    [Test]
    public async Task MovingDoesNotHideCrit()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        var mobState = server.System<MobStateSystem>();
        var godmode = server.System<SharedGodmodeSystem>();
        var sprites = client.System<SpriteSystem>();

        var prototypes = new List<string>();
        await client.WaitPost(() =>
        {
            var factory = client.EntMan.ComponentFactory;
            prototypes = client.ProtoMan.EnumeratePrototypes<EntityPrototype>()
                .Where(proto => !proto.Abstract
                    && !pair.IsTestPrototype(proto)
                    && proto.HasComp<SpriteMovementComponent>(factory)
                    && proto.HasComp<DamageStateVisualsComponent>(factory)
                    && proto.HasComp<MobStateComponent>(factory))
                .Select(proto => proto.ID)
                .Order()
                .ToList();
        });
        Assert.That(prototypes, Does.Contain("MobHamsterHamlet"));

        var mobs = new Dictionary<string, EntityUid>();
        await server.WaitPost(() =>
        {
            for (var i = 0; i < prototypes.Count; i++)
            {
                var uid = server.EntMan.SpawnEntity(prototypes[i], new MapCoordinates(new Vector2(i * 5, 20), map.MapId));
                // The creature must change its state and move only when the test says so.
                server.EntMan.RemoveComponent<HTNComponent>(uid);
                godmode.EnableGodmode(uid);
                mobState.ChangeMobState(uid, MobState.Alive);
                mobs[prototypes[i]] = uid;
            }
        });
        await pair.RunTicksSync(10);

        // Alive creatures still run.
        await Move(true);
        await CheckMoving();
        await Move(false);

        foreach (var state in new[] { MobState.Critical, MobState.Dead })
        {
            // The key is held while the creature falls.
            await Move(true);
            await server.WaitPost(() =>
            {
                foreach (var uid in mobs.Values)
                {
                    if (server.EntMan.EntityExists(uid) && mobState.HasState(uid, state))
                        mobState.ChangeMobState(uid, state);
                }
            });
            await pair.RunTicksSync(10);
            await CheckDamaged(state, "falls while moving");

            await Move(false);
            await CheckDamaged(state, "releases the key");

            await Move(true);
            await CheckDamaged(state, "presses the key");

            await Move(false);
            await CheckDamaged(state, "releases the key again");
        }

        await server.WaitPost(() =>
        {
            foreach (var uid in mobs.Values)
            {
                if (server.EntMan.EntityExists(uid))
                    mobState.ChangeMobState(uid, MobState.Alive);
            }
        });
        await pair.RunTicksSync(10);

        // Revived creatures run again.
        await Move(true);
        await CheckMoving();

        await pair.CleanReturnAsync();
        return;

        async Task Move(bool moving)
        {
            await server.WaitPost(() =>
            {
                foreach (var uid in mobs.Values)
                {
                    if (!server.EntMan.EntityExists(uid))
                        continue;

                    var ev = new SpriteMoveEvent(moving);
                    server.EntMan.EventBus.RaiseLocalEvent(uid, ref ev);
                }
            });
            await pair.RunTicksSync(5);
        }

        async Task CheckMoving()
        {
            await client.WaitAssertion(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    var hamletChecked = false;
                    foreach (var (id, uid, sprite) in Visible())
                    {
                        foreach (var (key, data) in client.EntMan.GetComponent<SpriteMovementComponent>(uid).MovementLayers)
                        {
                            if (data.State == null || !sprites.TryGetLayer((uid, sprite), key, out var layer, false))
                                continue;

                            Assert.That(layer.State.Name, Is.EqualTo(data.State), $"{id} does not run while alive");
                            hamletChecked |= id == "MobHamsterHamlet";
                        }
                    }

                    Assert.That(hamletChecked);
                }
            });
        }

        async Task CheckDamaged(MobState state, string moment)
        {
            await client.WaitAssertion(() =>
            {
                using (Assert.EnterMultipleScope())
                {
                    var hamletChecked = false;
                    foreach (var (id, uid, sprite) in Visible())
                    {
                        if (client.EntMan.GetComponent<MobStateComponent>(uid).CurrentState != state
                            || !client.EntMan.GetComponent<DamageStateVisualsComponent>(uid).States.TryGetValue(state, out var layers))
                        {
                            continue;
                        }

                        foreach (var (key, expected) in layers)
                        {
                            if (!sprites.TryGetLayer((uid, sprite), key, out var layer, false))
                                continue;

                            Assert.That(layer.State.Name, Is.EqualTo(expected), $"{id} is not drawn as {state} when the player {moment}");
                            hamletChecked |= id == "MobHamsterHamlet";
                        }
                    }

                    Assert.That(hamletChecked);
                }
            });
        }

        IEnumerable<(string Id, EntityUid Uid, SpriteComponent Sprite)> Visible()
        {
            foreach (var (id, uid) in mobs)
            {
                var clientUid = pair.ToClientUid(uid);
                if (client.EntMan.TryGetComponent(clientUid, out SpriteComponent? sprite))
                    yield return (id, clientUid, sprite);
            }
        }
    }
}
