using System.Linq;
using Content.Server.Ghost.Roles.Components;
using Content.Shared._Maid.Salvage;
using Content.Shared.Salvage;
using Content.Shared.Salvage.Expeditions;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class ExpeditionMegafaunaTest
{
    /// <summary>
    /// Ghosts can play as the creature an elimination mission is about.
    /// </summary>
    [Test]
    public async Task MegafaunaHasGhostRole()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var factory = server.ResolveDependency<IComponentFactory>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var salvage = server.EntMan.System<SharedSalvageSystem>();

        await server.WaitAssertion(() =>
        {
            var factions = protoMan.EnumeratePrototypes<SalvageFactionPrototype>().ToList();
            Assert.That(factions, Is.Not.Empty);

            Assert.Multiple(() =>
            {
                foreach (var faction in factions)
                {
                    if (!salvage.TryGetObjectivePrototype(SalvageMissionType.Elimination, faction.ID, out var target))
                        continue;

                    var proto = protoMan.Index(target);
                    Assert.That(proto.TryGetComponent<GhostRoleComponent>(out _, factory), $"{target} of {faction.ID} has no ghost role");
                    Assert.That(proto.TryGetComponent<GhostTakeoverAvailableComponent>(out _, factory), $"{target} of {faction.ID} cannot be taken over");
                }
            });
        });

        await pair.CleanReturnAsync();
    }
}
