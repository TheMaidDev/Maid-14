#nullable enable
using Content.Shared.VendingMachines;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class VendingStockTest
{
    [Test]
    public async Task MachinesStartFull()
    {
        await using var pair = await PoolManager.GetServerClient();
        var factory = pair.Server.ResolveDependency<IComponentFactory>();
        var prototypes = pair.Server.ResolveDependency<IPrototypeManager>();

        Assert.Multiple(() =>
        {
            foreach (var proto in prototypes.EnumeratePrototypes<EntityPrototype>())
            {
                if (proto.TryGetComponent<VendingMachineComponent>(out var vending, factory))
                    Assert.That(vending.InitialStockQuality, Is.EqualTo(1f), proto.ID);
            }
        });

        await pair.CleanReturnAsync();
    }
}
