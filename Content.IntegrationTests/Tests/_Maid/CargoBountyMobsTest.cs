#nullable enable

using System.Linq;
using Content.Server.Cargo.Components;
using Content.Server.Cargo.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.Labels.EntitySystems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class CargoBountyMobsTest
{
    private const string Crate = "CrateGenericSteel";
    private const string CrateContainer = "entity_storage";
    private const string Bag = "ClothingBackpack";
    private const string BagContainer = "storagebase";

    /// <summary>
    /// Only dead mobs satisfy the bounties for mice and carp, the extra ones leave with the crate for no extra pay.
    /// Everything alive and all other mobs block the crate.
    /// </summary>
    [Test]
    [TestCase("BountyMouse", "MobMouse", 5, 0, 0, 0, false, null, true, 2400)]
    [TestCase("BountyMouse", "MobMouse", 5, 3, 0, 0, false, null, true, 2400)]
    [TestCase("BountyMouse", "MobMouse", 5, 0, 2, 0, false, null, true, 2400)]
    [TestCase("BountyMouse", "MobMouse", 0, 0, 6, 0, false, null, true, 2400)]
    [TestCase("BountyCarp", "MobCarp", 1, 1, 0, 0, false, null, true, 12500)]
    [TestCase("BountyMouse", "MobMouse", 4, 0, 0, 0, false, null, false, null)]
    [TestCase("BountyMouse", "MobMouse", 5, 0, 0, 1, false, null, false, null)]
    [TestCase("BountyMouse", "MobMouse", 5, 0, 0, 1, true, null, false, null)]
    [TestCase("BountyMouse", "MobMouse", 4, 0, 0, 2, false, null, false, null)]
    [TestCase("BountyMouse", "MobMouse", 4, 0, 0, 2, true, null, false, null)]
    [TestCase("BountyMouse", "MobMouse", 4, 0, 0, 1, false, null, false, null)]
    [TestCase("BountyMouse", "MobMouse", 4, 0, 0, 1, true, null, false, null)]
    [TestCase("BountyCarp", "MobCarp", 1, 0, 0, 0, false, null, true, 12500)]
    [TestCase("BountyCarp", "MobCarp", 0, 0, 0, 1, false, null, false, null)]
    [TestCase("BountyCarp", "MobCarp", 1, 0, 0, 1, true, null, false, null)]
    [TestCase("BountyBrain", "PositronicBrain", 0, 0, 0, 1, false, null, true, null)]
    [TestCase("BountyMouse", "MobMouse", 5, 1, 0, 0, false, "MobHamster", false, null)]
    [TestCase(null, "MobMouse", 5, 1, 0, 0, false, null, false, null)]
    public async Task DeadMobsCompleteBounty(
        string? bounty,
        string mob,
        int needed,
        int extra,
        int inBag,
        int alive,
        bool aliveFirst,
        string? foreign,
        bool canSell,
        int? price)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();
        var cargo = server.System<CargoSystem>();
        var pricing = server.System<PricingSystem>();
        var containers = server.System<SharedContainerSystem>();
        var mobState = server.System<MobStateSystem>();

        await server.WaitAssertion(() =>
        {
            var crate = entMan.SpawnEntity(Crate, map.GridCoords);
            var station = entMan.SpawnEntity(null, map.MapCoords);

            if (bounty != null)
            {
                var database = entMan.AddComponent<StationCargoBountyDatabaseComponent>(station);
                database.Bounties.Clear();
                Assert.That(cargo.TryAddBounty(station, bounty, database));

                var label = entMan.SpawnEntity("PaperCargoBountyManifest", map.GridCoords);
                cargo.SetupBountyLabel(label, station, database.Bounties.Single());
                Assert.That(containers.Insert(label, containers.GetContainer(crate, LabelSystem.ContainerName)));
            }

            // The first ones are counted, the order must not matter.
            if (aliveFirst)
                PutAlive();

            for (var i = 0; i < needed + extra; i++)
                Put(mob, crate, CrateContainer, MobState.Dead);

            if (inBag > 0)
            {
                var bag = entMan.SpawnEntity(Bag, map.GridCoords);
                Assert.That(containers.Insert(bag, containers.GetContainer(crate, CrateContainer)));
                for (var i = 0; i < inBag; i++)
                    Put(mob, bag, BagContainer, MobState.Dead);
            }

            if (!aliveFirst)
                PutAlive();

            if (foreign != null)
                Put(foreign, crate, CrateContainer, MobState.Dead);

            Assert.That(cargo.CanSell(crate, entMan.GetComponent<TransformComponent>(crate)), Is.EqualTo(canSell));

            if (price != null)
                Assert.That(pricing.GetPrice(crate), Is.EqualTo(price.Value).Within(0.01));

            entMan.DeleteEntity(crate);
            entMan.DeleteEntity(station);

            void PutAlive()
            {
                for (var i = 0; i < alive; i++)
                    Put(mob, crate, CrateContainer, MobState.Alive);
            }
        });

        await pair.CleanReturnAsync();

        void Put(string proto, EntityUid holder, string container, MobState state)
        {
            var uid = entMan.SpawnEntity(proto, map.GridCoords);
            mobState.ChangeMobState(uid, state);
            Assert.That(containers.Insert(uid, containers.GetContainer(holder, container)));
        }
    }

    /// <summary>
    /// Two labels printed for one bounty: only the crate that gets the reward takes the extra dead mice,
    /// the other one would be paid for them at their own price.
    /// </summary>
    [Test]
    public async Task SecondCrateOfOneBountyTakesNoExtraMobs()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();
        var cargo = server.System<CargoSystem>();
        var pricing = server.System<PricingSystem>();
        var containers = server.System<SharedContainerSystem>();
        var mobState = server.System<MobStateSystem>();

        await server.WaitAssertion(() =>
        {
            var station = entMan.SpawnEntity(null, map.MapCoords);
            var database = entMan.AddComponent<StationCargoBountyDatabaseComponent>(station);
            database.Bounties.Clear();
            Assert.That(cargo.TryAddBounty(station, "BountyMouse", database));
            var bounty = database.Bounties.Single();

            var first = MakeCrate();
            var second = MakeCrate();

            Assert.That(cargo.CanSell(first, entMan.GetComponent<TransformComponent>(first)));
            Assert.That(pricing.GetPrice(first), Is.EqualTo(2400).Within(0.01));
            Assert.That(cargo.CanSell(second, entMan.GetComponent<TransformComponent>(second)), Is.False);

            entMan.DeleteEntity(first);
            entMan.DeleteEntity(second);
            entMan.DeleteEntity(station);

            EntityUid MakeCrate()
            {
                var crate = entMan.SpawnEntity(Crate, map.GridCoords);
                var label = entMan.SpawnEntity("PaperCargoBountyManifest", map.GridCoords);
                cargo.SetupBountyLabel(label, station, bounty);
                Assert.That(containers.Insert(label, containers.GetContainer(crate, LabelSystem.ContainerName)));

                for (var i = 0; i < 6; i++)
                {
                    var mouse = entMan.SpawnEntity("MobMouse", map.GridCoords);
                    mobState.ChangeMobState(mouse, MobState.Dead);
                    Assert.That(containers.Insert(mouse, containers.GetContainer(crate, CrateContainer)));
                }

                return crate;
            }
        });

        await pair.CleanReturnAsync();
    }
}
