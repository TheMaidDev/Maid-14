using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Content.MapRenderer.Painters;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.MapRenderer._Maid;

/// <summary>
/// <c>--tile</c> output of one map for the website map viewer: a tile pyramid per grid,
/// plus <c>map.json</c> and the shared <c>index.json</c> with <c>--viewer</c>.
/// </summary>
public sealed class TiledMapWriter
{
    private readonly string _directory;
    private readonly int _tileSize;
    private readonly OutputFormat _format;
    private readonly TiledMapData _data;

    // Stations spawn at a random world position: anchor everything to the first grid,
    // so tiles and shared viewer links stay the same between renders.
    private (int X, int Y)? _anchor;

    public TiledMapWriter(string directory, string mapId, MapViewerData viewerData, int tileSize, OutputFormat format)
    {
        _directory = directory;
        _tileSize = tileSize;
        _format = format;
        _data = new TiledMapData
        {
            Id = mapId,
            Name = viewerData.Name,
            TileSize = tileSize,
            Format = format.ToString(),
            Parallax = viewerData.MaidParallax,
        };
    }

    public async Task WriteGridAsync(RenderedGridImage<Rgba32> renderedGrid, int index)
    {
        var image = renderedGrid.Image;
        var gridPath = index.ToString();
        var tileDir = Path.Combine(_directory, gridPath);
        if (Directory.Exists(tileDir))
            Directory.Delete(tileDir, recursive: true);

        // Grid image placement in the shared map pixel space (y down)
        var worldOrigin = renderedGrid.Offset + renderedGrid.LocalOrigin;
        var rawX = (int) MathF.Round(worldOrigin.X * TilePainter.TileImageSize);
        var rawY = (int) MathF.Round(-worldOrigin.Y * TilePainter.TileImageSize) - image.Height;
        _anchor ??= (rawX, rawY);
        var originX = rawX - _anchor.Value.X;
        var originY = rawY - _anchor.Value.Y;
        var levels = TileWriter.GetLevelCount(image.Width, image.Height, _tileSize);

        Console.WriteLine($"Writing grid of size {image.Width}x{image.Height} as {_tileSize}px tiles ({levels} levels) to {tileDir}");

        var count = await TileWriter.SavePyramidAsync(image, tileDir, originX, originY, _tileSize, levels, _format);
        Console.WriteLine($"Wrote {count} tiles");

        _data.Grids.Add(new TiledGridData
        {
            Id = gridPath,
            Path = gridPath,
            Bounds = [originX, originY, originX + image.Width, originY + image.Height],
            Levels = levels,
        });
    }

    public async Task WriteJsonAsync(string outputPath)
    {
        _data.UpdateBounds();
        var json = JsonSerializer.Serialize(_data, TiledMapData.JsonOptions);
        await File.WriteAllTextAsync(Path.Combine(_directory, "map.json"), json);
        await TiledMapIndex.UpdateAsync(outputPath, _data);
    }
}
