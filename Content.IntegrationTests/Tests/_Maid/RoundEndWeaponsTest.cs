using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Goobstation.Maths.FixedPoint;
using Content.Server._Maid.Other.MeleeBlock;
using Content.Server._Maid.RoundEndWeapons;
using Content.Server.Body.Systems;
using Content.Shared._Maid.Weapons.Melee.BloodDagger;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.GameTicking;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Item;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class RoundEndWeaponsTest
{
    /// <summary>
    /// Everyone gets a weapon from the same list right into the active hand, the other hand is left alone.
    /// </summary>
    [Test]
    public async Task EveryoneGetsWeaponFromTheSameList()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entMan = server.EntMan;
        var hands = server.System<SharedHandsSystem>();
        var map = await pair.CreateTestMap();
        var sessions = await server.AddDummySessions(4);
        await server.WaitRunTicks(5); // They join the game on the next tick, and that breaks if they are already gone

        await server.WaitAssertion(() =>
        {
            var ranged = server.ProtoMan.Index(RoundEndWeaponsSystem.RangedWeapons).Weights;
            var melee = server.ProtoMan.Index(RoundEndWeaponsSystem.MeleeWeapons).Weights;
            Assert.That(ranged.Keys.Intersect(melee.Keys), Is.Empty);

            var rangedRounds = 0;
            var meleeRounds = 0;

            // Enough rounds to be sure that both lists are used
            for (var round = 0; round < 100; round++)
            {
                var players = new List<EntityUid>();
                foreach (var session in sessions)
                {
                    var player = entMan.SpawnEntity("MobHuman", map.GridCoords);
                    server.PlayerMan.SetAttachedEntity(session, player);
                    players.Add(player);
                }

                var active = new Dictionary<EntityUid, EntityUid>();
                var other = new Dictionary<EntityUid, EntityUid>();
                foreach (var player in players)
                {
                    active[player] = entMan.SpawnEntity("Crowbar", map.GridCoords);
                    other[player] = entMan.SpawnEntity("Wrench", map.GridCoords);
                    Assert.That(hands.TryPickupAnyHand(player, active[player]));
                    Assert.That(hands.TryPickupAnyHand(player, other[player]));
                    Assert.That(hands.GetActiveItem(player), Is.EqualTo(active[player]));
                }

                var ev = new RoundEndMessageEvent(string.Empty, string.Empty, TimeSpan.Zero, 0, 0, [], null);
                entMan.EventBus.RaiseEvent(EventSource.Local, ev);

                foreach (var player in players)
                {
                    Assert.That(hands.GetActiveItem(player), Is.Not.Null);
                }

                var weapons = players
                    .Select(player => new EntProtoId(entMan.GetComponent<MetaDataComponent>(hands.GetActiveItem(player)!.Value).EntityPrototype!.ID))
                    .ToList();

                if (weapons.All(x => ranged.ContainsKey(x.Id)))
                    rangedRounds++;
                else if (weapons.All(x => melee.ContainsKey(x.Id)))
                    meleeRounds++;
                else
                    Assert.Fail($"The weapons are not from the same list: {string.Join(", ", weapons)}");

                foreach (var player in players)
                {
                    Assert.That(hands.IsHolding(player, active[player]), Is.False);
                    Assert.That(hands.IsHolding(player, other[player]),
                        Is.Not.EqualTo(entMan.HasComponent<MultiHandedItemComponent>(hands.GetActiveItem(player))));
                }

                foreach (var (session, player) in sessions.Zip(players))
                {
                    server.PlayerMan.SetAttachedEntity(session, null);
                    entMan.DeleteEntity(player);
                    entMan.DeleteEntity(active[player]);
                    entMan.DeleteEntity(other[player]);
                }
            }

            Assert.That(rangedRounds, Is.GreaterThan(0));
            Assert.That(meleeRounds, Is.GreaterThan(0));
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Every weapon ends up in the active hand, even if both hands are busy.
    /// </summary>
    [Test]
    public async Task EveryWeaponFitsInHands()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var hands = server.System<SharedHandsSystem>();
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var ranged = server.ProtoMan.Index(RoundEndWeaponsSystem.RangedWeapons).Weights;
            var melee = server.ProtoMan.Index(RoundEndWeaponsSystem.MeleeWeapons).Weights;

            Assert.Multiple(() =>
            {
                foreach (var id in ranged.Keys.Concat(melee.Keys))
                {
                    var player = entMan.SpawnEntity("MobHuman", map.GridCoords);
                    hands.TryPickupAnyHand(player, entMan.SpawnEntity("Crowbar", map.GridCoords));
                    hands.TryPickupAnyHand(player, entMan.SpawnEntity("Wrench", map.GridCoords));

                    var weapon = server.System<RoundEndWeaponsSystem>()
                        .GiveWeapon((player, entMan.GetComponent<HandsComponent>(player)), id.Id);
                    Assert.That(hands.GetActiveItem(player), Is.EqualTo(weapon), id.Id);
                }
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EnergyCrossbowPoisonsAndStuns()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        EntityUid target = default;
        await server.WaitPost(() =>
        {
            var shooter = entMan.SpawnEntity("MobHuman", map.MapCoords);
            target = entMan.SpawnEntity("MobHuman", map.MapCoords.Offset(new Vector2(3f, 0f)));
            var crossbow = entMan.SpawnEntity("EnergyCrossbowMini", map.MapCoords);
            server.System<SharedHandsSystem>().TryPickupAnyHand(shooter, crossbow);
            server.System<SharedCombatModeSystem>().SetInCombatMode(shooter, true);
            server.System<SharedGunSystem>().AttemptShoot(shooter,
                crossbow,
                entMan.GetComponent<GunComponent>(crossbow),
                entMan.GetComponent<TransformComponent>(target).Coordinates,
                target);
        });

        await PoolManager.WaitUntil(server, () => GetDamage(entMan, target, "Poison") > 0, maxTicks: 60);

        await server.WaitAssertion(() =>
        {
            Assert.That(GetDamage(entMan, target, "Poison"), Is.GreaterThan(FixedPoint2.Zero));
            Assert.That(entMan.HasComponent<StunnedComponent>(target));
            Assert.That(entMan.HasComponent<KnockedDownComponent>(target));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BloodDaggerCritHurtsMoreAndHeals()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var damageable = server.System<DamageableSystem>();
            var brute = server.ProtoMan.Index<DamageGroupPrototype>("Brute");

            var attacker = entMan.SpawnEntity("MobHuman", map.MapCoords);
            var dagger = entMan.SpawnEntity("BloodSuckerDagger", map.MapCoords);
            var comp = entMan.GetComponent<BloodDaggerComponent>(dagger);
            server.System<SharedHandsSystem>().TryPickupAnyHand(attacker, dagger);
            server.System<SharedCombatModeSystem>().SetInCombatMode(attacker, true);
            damageable.TryChangeDamage(attacker, new DamageSpecifier(brute, 60), true);

            var attackerDamage = entMan.GetComponent<DamageableComponent>(attacker).TotalDamage;

            comp.CritChance = 0f;
            comp.CritChancePerMiss = 0f;
            var normal = Hit();
            Assert.That(normal, Is.GreaterThan(FixedPoint2.Zero));
            Assert.That(entMan.GetComponent<DamageableComponent>(attacker).TotalDamage, Is.EqualTo(attackerDamage));

            comp.CritChance = 1f;
            var crit = Hit();
            Assert.That(crit, Is.GreaterThan(normal * 2));
            Assert.That(entMan.GetComponent<DamageableComponent>(attacker).TotalDamage, Is.LessThan(attackerDamage));

            FixedPoint2 Hit()
            {
                var target = entMan.SpawnEntity("MobHuman", map.MapCoords);
                var weapon = entMan.GetComponent<MeleeWeaponComponent>(dagger);
                weapon.NextAttack = TimeSpan.Zero;
                Assert.That(server.System<SharedMeleeWeaponSystem>().AttemptLightAttack(attacker, dagger, weapon, target));
                var damage = GetDamage(entMan, target, "Slash");
                entMan.DeleteEntity(target);
                return damage;
            }
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// The dagger heals only by the blood it has really drained, so bloodless targets and blocked hits give nothing.
    /// </summary>
    [Test]
    public async Task BloodDaggerHealsOnlyByDrainedBlood([Values] bool wide)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var full = GetHealing("MobHuman");
            Assert.That(full, Is.GreaterThan(FixedPoint2.Zero));

            var almostEmpty = GetHealing("MobHuman", blood: 2);
            Assert.That(almostEmpty, Is.GreaterThan(FixedPoint2.Zero));
            Assert.That(almostEmpty, Is.LessThan(full / 2));

            Assert.That(GetHealing("MobHuman", blood: 0), Is.EqualTo(FixedPoint2.Zero));
            Assert.That(GetHealing("MobIPC", blood: 0), Is.EqualTo(FixedPoint2.Zero));
            Assert.That(GetHealing("MobHuman", block: true), Is.EqualTo(FixedPoint2.Zero));
        });

        await pair.CleanReturnAsync();

        FixedPoint2 GetHealing(string targetId, int? blood = null, bool block = false)
        {
            var hands = server.System<SharedHandsSystem>();
            var melee = server.System<SharedMeleeWeaponSystem>();

            var attacker = entMan.SpawnEntity("MobHuman", map.MapCoords);
            var dagger = entMan.SpawnEntity("BloodSuckerDagger", map.MapCoords);
            hands.TryPickupAnyHand(attacker, dagger);
            server.System<SharedCombatModeSystem>().SetInCombatMode(attacker, true);
            server.System<DamageableSystem>().TryChangeDamage(attacker,
                new DamageSpecifier(server.ProtoMan.Index<DamageGroupPrototype>("Brute"), 60),
                true);

            var comp = entMan.GetComponent<BloodDaggerComponent>(dagger);
            comp.CritChance = 1f;
            comp.MinDrain = 10;
            comp.MaxDrain = 10;

            var target = entMan.SpawnEntity(targetId, map.MapCoords);
            if (blood != null)
                server.System<BloodstreamSystem>().TryModifyBloodLevel(target, blood.Value - GetBlood(target));

            if (block)
            {
                var staff = entMan.SpawnEntity("HolyStaff", map.MapCoords);
                entMan.GetComponent<MeleeBlockComponent>(staff).BlockChance = 1f;
                Assert.That(hands.TryPickupAnyHand(target, staff));
            }

            var bloodBefore = GetBlood(target);
            if (blood != null)
                Assert.That(bloodBefore, Is.EqualTo(FixedPoint2.New(blood.Value)));

            var damageBefore = entMan.GetComponent<DamageableComponent>(attacker).TotalDamage;
            var weapon = entMan.GetComponent<MeleeWeaponComponent>(dagger);
            weapon.NextAttack = TimeSpan.Zero;
            Assert.That(wide
                ? melee.AttemptHeavyAttack(attacker, dagger, weapon, [target], entMan.GetComponent<TransformComponent>(target).Coordinates)
                : melee.AttemptLightAttack(attacker, dagger, weapon, target));

            // Without this the dagger could give no healing just because it has missed
            Assert.That(GetDamage(entMan, target, "Slash") > 0, Is.Not.EqualTo(block));
            if (block)
                Assert.That(GetBlood(target), Is.EqualTo(bloodBefore));

            var healing = damageBefore - entMan.GetComponent<DamageableComponent>(attacker).TotalDamage;
            entMan.DeleteEntity(target);
            entMan.DeleteEntity(attacker);
            return healing;
        }

        FixedPoint2 GetBlood(EntityUid uid)
        {
            return entMan.TryGetComponent<BloodstreamComponent>(uid, out var bloodstream)
                   && server.System<SharedSolutionContainerSystem>().TryGetSolution(uid, bloodstream.BloodSolutionName, out _, out var solution)
                ? solution.Volume
                : FixedPoint2.Zero;
        }
    }

    private static FixedPoint2 GetDamage(IEntityManager entMan, EntityUid uid, string type)
    {
        return entMan.GetComponent<DamageableComponent>(uid).Damage.DamageDict.GetValueOrDefault(type);
    }
}
