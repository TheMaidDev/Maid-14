using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Content.Client.Parallax.Data;
using Content.IntegrationTests.Pair;
using Content.Server.GameTicking;
using Content.Shared.Parallax;
using Robust.Shared.ContentPack;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.MapRenderer._Maid;

/// <summary>
/// Exports the map's real parallax (from its <see cref="ParallaxComponent"/>) for the website map viewer.
/// Only image layers are exported: generated star layers are created by the client at runtime.
/// </summary>
public static class ParallaxExporter
{
    private const string DefaultParallax = "Default";

    public static async Task<List<TiledParallaxLayer>> ExportAsync(
        TestPair pair,
        IReadOnlyList<Entity<MapGridComponent>> grids,
        ParallaxOutput output)
    {
        var parallaxId = DefaultParallax;

        await pair.Server.WaitPost(() =>
        {
            var entMan = pair.Server.EntMan;

            var mapUid = grids.Count > 0
                ? entMan.GetComponent<TransformComponent>(grids[0]).MapUid
                : pair.Server.System<SharedMapSystem>().GetMapOrInvalid(entMan.System<GameTicker>().DefaultMap);

            if (mapUid != null && entMan.TryGetComponent(mapUid, out ParallaxComponent? parallax))
                parallaxId = parallax.Parallax;
        });

        var layers = new List<TiledParallaxLayer>();

        await pair.Client.WaitPost(() =>
        {
            var protoMan = pair.Client.ProtoMan;
            if (!protoMan.TryIndex<ParallaxPrototype>(parallaxId, out var prototype))
                prototype = protoMan.Index<ParallaxPrototype>(DefaultParallax);

            var res = pair.Client.InstanceDependencyCollection.Resolve<IResourceManager>();

            foreach (var layer in prototype.Layers)
            {
                if (layer.Texture is not ImageParallaxTextureSource image)
                    continue;

                layers.Add(new TiledParallaxLayer
                {
                    Url = output.ReferenceResourceFile(res, image.Path).Replace('\\', '/'),
                    Slowness = layer.Slowness,
                    Scale = [layer.Scale.X, layer.Scale.Y],
                    Tiled = layer.Tiled,
                });
            }

            System.Console.WriteLine($"Exported {layers.Count} image layers of parallax '{prototype.ID}' " +
                                     $"(skipped {prototype.Layers.Count - layers.Count} generated layers)");
        });

        return layers;
    }
}
