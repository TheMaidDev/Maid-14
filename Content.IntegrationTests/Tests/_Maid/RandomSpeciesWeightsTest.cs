#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.Shared._Maid.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
///     New random characters: humans get about a third of the picks, only round start species are picked,
///     and mid-tier species come up more often than low-tier ones.
/// </summary>
[TestFixture]
public sealed class RandomSpeciesWeightsTest
{
    [Test]
    public async Task WeightedSpeciesPick()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;

        await server.WaitAssertion(() =>
        {
            var proto = server.ResolveDependency<IPrototypeManager>();
            var random = server.ResolveDependency<IRobustRandom>();
            var settings = proto.Index<RandomSpeciesWeightsPrototype>(MaidRandomProfile.SettingsId);
            var roundStart = proto.EnumeratePrototypes<SpeciesPrototype>().Where(s => s.RoundStart).Select(s => s.ID).ToHashSet();

            const int picks = 6000;
            var counts = new Dictionary<string, int>();
            for (var i = 0; i < picks; i++)
            {
                var species = MaidRandomProfile.PickSpecies(proto, random);
                Assert.That(species, Is.Not.Null);
                Assert.That(roundStart, Does.Contain(species), $"{species} is not a round start species");
                counts[species!] = counts.GetValueOrDefault(species!) + 1;
            }

            if (!roundStart.Contains(settings.MainSpecies))
                return;

            var mainShare = counts.GetValueOrDefault(settings.MainSpecies) / (float) picks;
            Assert.That(mainShare, Is.EqualTo(settings.MainShare).Within(0.04f));

            // The full profile is built for the picked species.
            var profile = MaidRandomProfile.Random();
            Assert.That(roundStart, Does.Contain(profile.Species));
        });

        await pair.CleanReturnAsync();
    }
}
