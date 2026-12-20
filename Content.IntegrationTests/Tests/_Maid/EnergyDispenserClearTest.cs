#nullable enable
using Content.Goobstation.Shared.Chemistry;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
///     Clearing the beaker in an energy dispenser empties it, but does not give energy back.
/// </summary>
[TestFixture]
public sealed class EnergyDispenserClearTest
{
    [Test]
    public async Task ClearDoesNotRefundEnergy()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var solutions = entMan.System<SharedSolutionContainerSystem>();
            var battery = entMan.System<BatterySystem>();

            var dispenser = entMan.SpawnEntity("EnergyChemDispenser", map.GridCoords);
            var beaker = entMan.SpawnEntity("Beaker", map.GridCoords);

            // A reagent the dispenser cannot make: this used to refill the whole battery.
            Assert.That(solutions.TryGetFitsInDispenser(beaker, out var soln, out _));
            Assert.That(solutions.TryAddReagent(soln!.Value, "Blood", 30));
            Assert.That(entMan.System<ItemSlotsSystem>().TryInsert(dispenser, SharedEnergyReagentDispenser.OutputSlotName, beaker, null));

            battery.SetCharge(dispenser, 10);
            entMan.EventBus.RaiseLocalEvent(dispenser, new EnergyReagentDispenserClearContainerSolutionMessage());

            Assert.Multiple(() =>
            {
                Assert.That(entMan.GetComponent<BatteryComponent>(dispenser).CurrentCharge, Is.EqualTo(10f));
                Assert.That(soln.Value.Comp.Solution.Volume.Float(), Is.Zero);
            });
        });

        await pair.CleanReturnAsync();
    }
}
