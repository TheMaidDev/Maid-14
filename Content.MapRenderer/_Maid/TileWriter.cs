using System;
using System.IO;
using System.Threading.Tasks;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Content.MapRenderer._Maid;

/// <summary>
///     Saves rendered grid images as a tile pyramid for the website map viewer.
/// </summary>
public static class TileWriter
{
    private static async Task SaveImageAsync(Image<Rgba32> image, string path, OutputFormat format)
    {
        switch (format)
        {
            case OutputFormat.webp:
                var encoder = new WebpEncoder
                {
                    Method = WebpEncodingMethod.BestQuality,
                    FileFormat = WebpFileFormatType.Lossless,
                    TransparentColorMode = WebpTransparentColorMode.Preserve
                };

                await image.SaveAsync(path, encoder);
                break;

            default:
            case OutputFormat.png:
                await image.SaveAsPngAsync(path);
                break;
        }
    }

    /// <summary>
    ///     Number of pyramid levels needed until the whole image fits into a single tile.
    /// </summary>
    public static int GetLevelCount(int width, int height, int tileSize)
    {
        var levels = 1;
        for (var size = Math.Max(width, height); size > tileSize; size = (size + 1) / 2)
            levels++;

        return levels;
    }

    /// <summary>
    ///     Writes the image as a tile pyramid: <c>{directory}/{level}/{x}_{y}.{format}</c>.
    ///     Level 0 is full size, every next level is half the size of the previous one.
    ///     Tile indices are global: the image is placed at <paramref name="originX"/>, <paramref name="originY"/>
    ///     (full-size pixels, y down) and tile x,y of level L covers pixels [x * tileSize * 2^L, (x + 1) * tileSize * 2^L).
    ///     Fully transparent tiles are skipped.
    /// </summary>
    /// <returns>Number of written tiles.</returns>
    public static async Task<int> SavePyramidAsync(
        Image<Rgba32> image,
        string directory,
        int originX,
        int originY,
        int tileSize,
        int levels,
        OutputFormat format)
    {
        var written = 0;

        for (var level = 0; level < levels; level++)
        {
            var scale = 1 << level;
            using var scaled = level == 0
                ? image.Clone()
                : image.Clone(o => o.Resize(
                    Math.Max(1, (image.Width + scale - 1) / scale),
                    Math.Max(1, (image.Height + scale - 1) / scale),
                    KnownResamplers.Box));

            var x0 = FloorDiv(originX, scale);
            var y0 = FloorDiv(originY, scale);

            var levelDir = Path.Combine(directory, level.ToString());
            Directory.CreateDirectory(levelDir);

            for (var ty = FloorDiv(y0, tileSize); ty <= FloorDiv(y0 + scaled.Height - 1, tileSize); ty++)
            {
                for (var tx = FloorDiv(x0, tileSize); tx <= FloorDiv(x0 + scaled.Width - 1, tileSize); tx++)
                {
                    using var tile = new Image<Rgba32>(tileSize, tileSize);
                    var position = new Point(x0 - tx * tileSize, y0 - ty * tileSize);
                    tile.Mutate(o => o.DrawImage(scaled, position, 1f));

                    if (IsEmpty(tile))
                        continue;

                    await SaveImageAsync(tile, Path.Combine(levelDir, $"{tx}_{ty}.{format}"), format);
                    written++;
                }
            }
        }

        return written;
    }

    private static int FloorDiv(int a, int b)
    {
        return (int) Math.Floor((double) a / b);
    }

    private static bool IsEmpty(Image<Rgba32> image)
    {
        var empty = true;
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height && empty; y++)
            {
                foreach (var pixel in accessor.GetRowSpan(y))
                {
                    if (pixel.A == 0)
                        continue;

                    empty = false;
                    break;
                }
            }
        });

        return empty;
    }
}
