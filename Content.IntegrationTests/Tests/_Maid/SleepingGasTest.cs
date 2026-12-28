#nullable enable
using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Bed.Sleep;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage;
using Content.Shared.InteractionVerbs;
using Content.Shared.StatusEffectNew;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
[TestOf(typeof(SleepingSystem))]
public sealed class SleepingGasTest
{
    private static readonly ResPath TestMap = new("Maps/Test/Breathing/3by3-20oxy-80nit.yml");

    // One breath takes 1/5000 of the gas of a tile: 10 moles are 2.3 units of N2O per breath, 35 moles are 8 units.
    // Only the thick gas is poisonous: 0.5 damage per unit, 5 breaths in 20 seconds.
    // Every breath also adds 4 seconds of slowness per unit.
    [TestCase(10f, 0f, 0f)]
    [TestCase(35f, 12f, 28f)]
    public async Task CannotWakeUpWhileBreathingGas(float moles, float minPoison, float maxPoison)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var atmos = entMan.System<AtmosphereSystem>();
        var sleeping = entMan.System<SleepingSystem>();
        var status = entMan.System<StatusEffectsSystem>();

        EntityUid grid = default;
        EntityUid human = default;

        await server.WaitAssertion(() =>
        {
            entMan.System<SharedMapSystem>().CreateMap(out var mapId);
            Assert.That(entMan.System<MapLoaderSystem>().TryLoadGrid(mapId, TestMap, out var gridEnt));
            grid = gridEnt!.Value.Owner;
            human = entMan.SpawnEntity("MobHuman", new EntityCoordinates(grid, new Vector2(0.5f, 0.5f)));
        });

        bool Forced() => status.HasStatusEffect(human, SleepingSystem.StatusEffectForcedSleeping);

        await pair.RunSeconds(5);
        Assert.That(Forced(), Is.False, "Asleep without any gas");

        await server.WaitPost(() =>
        {
            foreach (var air in atmos.GetAllMixtures(grid, true))
            {
                air.AdjustMoles(Gas.NitrousOxide, moles);
            }
        });

        await PoolManager.WaitUntil(server, Forced, maxTicks: 600);

        // Several breaths: there must be no gap in which the sleeper can get up.
        for (var i = 0; i < 40; i++)
        {
            await pair.RunSeconds(0.5f);
            await server.WaitAssertion(() =>
            {
                Assert.That(Forced(), $"The gas let go after {i * 0.5f} seconds");
                Assert.That(sleeping.TryWaking(human), Is.False);
            });
        }

        var damage = entMan.GetComponent<DamageableComponent>(human).Damage.DamageDict;
        var poison = damage.TryGetValue("Poison", out var amount) ? amount.Float() : 0f;
        Assert.That(poison, Is.InRange(minPoison, maxPoison));

        var slowUntil = entMan.GetComponent<MovespeedModifierMetabolismComponent>(human).ModifierTimer;
        Assert.That((slowUntil - server.Timing.CurTime).TotalSeconds, Is.GreaterThan(15), "Not slow after the gas");

        await server.WaitPost(() =>
        {
            foreach (var air in atmos.GetAllMixtures(grid, true))
            {
                air.SetMoles(Gas.NitrousOxide, 0f);
            }
        });

        await pair.RunSeconds(60);
        Assert.That(Forced(), Is.False, "Still asleep long after the gas is gone");

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NoSleepingThroughTheInteractionMenu()
    {
        await using var pair = await PoolManager.GetServerClient();
        var protoMan = pair.Server.ProtoMan;

        Assert.Multiple(() =>
        {
            Assert.That(protoMan.HasIndex<InteractionVerbPrototype>("MakeSleepSelf"), Is.False);
            Assert.That(protoMan.HasIndex<InteractionVerbPrototype>("MakeSleepOther"), Is.False);
            Assert.That(protoMan.HasIndex<InteractionVerbPrototype>("ShakeOther"));
        });

        await pair.CleanReturnAsync();
    }
}
