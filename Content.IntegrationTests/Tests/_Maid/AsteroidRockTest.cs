using System.Linq;
using Content.Shared._Maid.IconSmoothing;
using Content.Shared.Mining.Components;
using Content.Shared.Parallax.Biomes;
using Content.Shared.Parallax.Biomes.Layers;
using Content.Shared.Procedural;
using Content.Shared.Procedural.DungeonLayers;
using Content.Shared.Random;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class AsteroidRockTest
{
    private static readonly EntProtoId AsteroidRock = "AsteroidRock";
    private static readonly EntProtoId GibtoniteRock = "AsteroidRockGibtonite";
    private static readonly ProtoId<BiomeTemplatePrototype> AsteroidBiome = "Asteroid";
    private static readonly ProtoId<WeightedRandomPrototype> AsteroidOre = "AsteroidOre";

    private static readonly ProtoId<DungeonConfigPrototype>[] AsteroidConfigs =
    {
        "BlobAsteroid",
        "ClusterAsteroid",
        "SpindlyAsteroid",
        "SwissCheeseAsteroid",
    };

    /// <summary>
    /// Icon smoothing puts rock corners over the prototype layers, ores have to stay above them.
    /// </summary>
    [Test]
    public async Task OresAreDrawnAboveRock()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var entMan = client.EntMan;
        var sprites = client.System<SpriteSystem>();
        var rocks = client.ProtoMan.EnumeratePrototypes<EntityPrototype>()
            .Where(p => !p.Abstract && p.Components.ContainsKey("IconSmoothOverlay"))
            .ToList();

        Assert.That(rocks.Select(p => p.ID), Does.Contain(GibtoniteRock.Id));

        await client.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var rock in rocks)
                {
                    var uid = entMan.SpawnEntity(rock.ID, MapCoordinates.Nullspace);
                    var states = entMan.GetComponent<SpriteComponent>(uid).AllLayers.Select(l => l.RsiState.Name).ToList();
                    var overlay = entMan.GetComponent<IconSmoothOverlayComponent>(uid).Layers.Select(l => l.State).ToList();

                    Assert.That(states, Is.EqualTo(new[] { "full", "rock_0", "rock_0", "rock_0", "rock_0" }.Concat(overlay)), rock.ID);
                    entMan.DeleteEntity(uid);
                }

                var gibtonite = entMan.SpawnEntity(GibtoniteRock, MapCoordinates.Nullspace);
                Assert.That(sprites.LayerMapTryGet(gibtonite, MiningScannerVisualLayers.Overlay, out var scanned, false));
                Assert.That(sprites.LayerMapTryGet(gibtonite, "gib", out var primed, false));
                Assert.That(primed, Is.EqualTo(scanned));
                entMan.DeleteEntity(gibtonite);
            });
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Magnet asteroids get their ores by replacing the rock of their biome, so both have to match.
    /// </summary>
    [Test]
    public async Task MagnetOresReplaceBiomeRock()
    {
        await using var pair = await PoolManager.GetServerClient();
        var protoMan = pair.Server.ProtoMan;

        var placed = protoMan.Index(AsteroidBiome).Layers
            .OfType<BiomeEntityLayer>()
            .SelectMany(l => l.Entities)
            .Select(e => e.Id)
            .ToList();
        Assert.That(placed, Does.Not.Contain(AsteroidRock.Id));

        Assert.Multiple(() =>
        {
            foreach (var ore in protoMan.Index(AsteroidOre).Weights.Keys)
            {
                Assert.That(placed, Does.Contain(protoMan.Index<OreDunGenPrototype>(ore).Replacement?.Id), ore);
            }

            foreach (var config in AsteroidConfigs)
            {
                foreach (var layer in protoMan.Index(config).Layers.OfType<OreDunGen>())
                {
                    Assert.That(placed, Does.Contain(layer.Replacement?.Id), config.Id);
                }
            }
        });

        await pair.CleanReturnAsync();
    }
}
