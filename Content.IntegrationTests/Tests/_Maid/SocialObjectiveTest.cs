using System.Linq;
using Content.Server.Mind.Filters;
using Content.Server.Objectives.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class SocialObjectiveTest
{
    [Test]
    public async Task DuplicateTargetsUseExistingObjectiveConditions()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            foreach (var role in new[] { "Traitor", "Corporate" })
            foreach (var kind in new[] { "Alive", "Progress" })
            {
                var id = $"Random{role}{kind}Objective";
                var uid = server.EntMan.Spawn(id, MapCoordinates.Nullspace);
                var picker = server.EntMan.GetComponent<PickRandomPersonComponent>(uid);
                var filter = picker.Filters.OfType<TargetObjectiveMindFilter>().Single();
                Assert.That(filter.Blacklist?.Components,
                    Is.EquivalentTo(new[] { "KeepAliveCondition", "HelpProgressCondition" }), id);
                server.EntMan.DeleteEntity(uid);
            }
        });
        await pair.CleanReturnAsync();
    }
}
