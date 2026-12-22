#nullable enable
using Content.Shared.VendingMachines;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class EmaggedVendingTest
{
    /// <summary>
    /// Emagged stock taken from WD, and Maid-only items that must stay out of it.
    /// </summary>
    [Test]
    public async Task EmaggedStock()
    {
        await using var pair = await PoolManager.GetServerClient();
        var proto = pair.Server.ResolveDependency<IPrototypeManager>();

        Assert.Multiple(() =>
        {
            Check("SecTechInventory", ("ExGrenade", 1), ("Truncheon", 1), ("SarinGasGrenade", 0));
            Check("NanoMedPlusInventory", ("StimpackMini", 1), ("SyringeMicroplastics", 0));
            Check("HotDrinksMachineInventory", ("DrinkNothing", 2));
            Check("PTechInventory", ("AgentIDCard", 1));
            Check("CigaretteMachineInventory", ("CigPackSyndicate", 2), ("CybersunFlippo", 0));
            Check("AtmosDrobeInventory", ("ClothingOuterSuitAtmosFire", 0));
            Assert.That(proto.Index<VendingMachineInventoryPrototype>("AtmosDrobeInventory").StartingInventory,
                Does.ContainKey(new EntProtoId("ClothingOuterSuitAtmosFire")));
        });

        await pair.CleanReturnAsync();
        return;

        void Check(string id, params (string Item, uint Amount)[] items)
        {
            var stock = proto.Index<VendingMachineInventoryPrototype>(id).EmaggedInventory;
            foreach (var (item, amount) in items)
            {
                uint actual = 0;
                stock?.TryGetValue(item, out actual);
                Assert.That(actual, Is.EqualTo(amount), $"{id}: {item}");
            }
        }
    }
}
