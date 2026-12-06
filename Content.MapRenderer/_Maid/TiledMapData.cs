using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace Content.MapRenderer._Maid;

/// <summary>
/// All coordinates are full-size pixels in a shared map space, y pointing down.
/// </summary>
public sealed class TiledMapData
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int TileSize { get; set; }
    public int Levels { get; set; }
    public string Format { get; set; } = string.Empty;

    /// <summary>Union of all grid bounds: [x0, y0, x1, y1].</summary>
    public int[] Bounds { get; set; } = [0, 0, 0, 0];

    public List<TiledGridData> Grids { get; set; } = new();

    /// <summary>Background layers, back to front. Empty unless rendered with --parallax.</summary>
    public List<TiledParallaxLayer> Parallax { get; set; } = new();

    public void UpdateBounds()
    {
        if (Grids.Count == 0)
            return;

        Bounds =
        [
            Grids.Min(g => g.Bounds[0]),
            Grids.Min(g => g.Bounds[1]),
            Grids.Max(g => g.Bounds[2]),
            Grids.Max(g => g.Bounds[3]),
        ];
        Levels = Grids.Max(g => g.Levels);
    }
}

public sealed class TiledGridData
{
    public string Id { get; set; } = string.Empty;

    /// <summary>Tile directory relative to the map directory.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>[x0, y0, x1, y1]</summary>
    public int[] Bounds { get; set; } = [0, 0, 0, 0];

    public int Levels { get; set; }
}

public sealed class TiledParallaxLayer
{
    /// <summary>Image path relative to the output root.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>1 — fixed to the screen, 0 — moves with the map (same as in game).</summary>
    public float Slowness { get; set; }

    public float[] Scale { get; set; } = [1, 1];
    public bool Tiled { get; set; } = true;
}

/// <summary>
/// <c>index.json</c> in the output root: the list of maps for the viewer's map picker.
/// </summary>
public sealed class TiledMapIndex
{
    public List<TiledMapIndexEntry> Maps { get; set; } = new();

    /// <summary>
    /// Adds or replaces the map entry, keeping maps rendered by earlier runs.
    /// </summary>
    public static async Task UpdateAsync(string outputPath, TiledMapData map)
    {
        var path = System.IO.Path.Combine(outputPath, "index.json");

        TiledMapIndex? index = null;
        if (File.Exists(path))
        {
            try
            {
                index = JsonSerializer.Deserialize<TiledMapIndex>(await File.ReadAllTextAsync(path), TiledMapData.JsonOptions);
            }
            catch (JsonException)
            {
                // Broken index — rebuild it from scratch.
            }
        }

        index ??= new TiledMapIndex();
        index.Maps.RemoveAll(m => m.Id == map.Id);
        index.Maps.Add(new TiledMapIndexEntry { Id = map.Id, Name = map.Name });
        index.Maps.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));

        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(index, TiledMapData.JsonOptions));
    }
}

public sealed class TiledMapIndexEntry
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
