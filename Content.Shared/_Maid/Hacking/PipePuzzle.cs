using Robust.Shared.Random;

namespace Content.Shared._Maid.Hacking;

/// <summary>
/// Pipe puzzle logic shared by server (generation / verification) and client (live solved check).
/// Grid is row-major (index = y * size + x), y grows downwards.
/// Source A feeds from the WEST side of cell (0,0); sink B is left through the EAST side of cell (size-1,size-1).
/// </summary>
public static class PipePuzzle
{
    // Direction bit flags, clockwise order.
    public const byte N = 1, E = 2, S = 4, W = 8;

    public const byte TypeEmpty = 0, TypeStraight = 1, TypeBend = 2, TypeT = 3, TypeCross = 4;

    public static int SizeFor(HackDifficulty d) => d switch
    {
        HackDifficulty.Easy => 6,
        HackDifficulty.Medium => 10,
        _ => 15,
    };

    public static float DefaultTime(HackDifficulty d) => d switch
    {
        HackDifficulty.Easy => 60f,
        HackDifficulty.Medium => 120f,
        _ => 180f,
    };

    private static byte BaseMask(byte type) => type switch
    {
        TypeStraight => (byte) (N | S),
        TypeBend => (byte) (N | E),
        TypeT => (byte) (N | E | W),
        TypeCross => (byte) (N | E | S | W),
        _ => 0,
    };

    /// <summary>Open sides of a tile after rotating it <paramref name="rot"/> quarter-turns clockwise.</summary>
    public static byte Mask(byte type, byte rot)
    {
        var m = BaseMask(type);
        for (var i = 0; i < (rot & 3); i++)
            m = (byte) (((m << 1) | (m >> 3)) & 0xF);
        return m;
    }

    private static byte Opposite(byte dir) => (byte) (((dir << 2) | (dir >> 2)) & 0xF);

    private static (int dx, int dy) Delta(byte dir) => dir switch
    {
        N => (0, -1),
        E => (1, 0),
        S => (0, 1),
        _ => (-1, 0),
    };

    private static readonly byte[] Dirs = { N, E, S, W };

    /// <summary>True if a path from A to B exists through connected pipes.</summary>
    public static bool IsSolved(int size, IReadOnlyList<byte> types, IReadOnlyList<byte> rotations)
    {
        if (size <= 0 || types.Count != size * size || rotations.Count != size * size)
            return false;

        var start = 0;
        if ((Mask(types[start], rotations[start]) & W) == 0)
            return false;

        var visited = new bool[size * size];
        var stack = new Stack<int>();
        stack.Push(start);
        visited[start] = true;
        var end = size * size - 1;

        while (stack.Count > 0)
        {
            var i = stack.Pop();
            var m = Mask(types[i], rotations[i]);
            if (i == end && (m & E) != 0)
                return true;

            var x = i % size;
            var y = i / size;
            foreach (var d in Dirs)
            {
                if ((m & d) == 0)
                    continue;
                var (dx, dy) = Delta(d);
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= size || ny >= size)
                    continue;
                var ni = ny * size + nx;
                if (visited[ni])
                    continue;
                if ((Mask(types[ni], rotations[ni]) & Opposite(d)) == 0)
                    continue;
                visited[ni] = true;
                stack.Push(ni);
            }
        }

        return false;
    }

    /// <summary>
    /// Generates a puzzle: a random winding path from A to B plus random decoy tiles, then scrambles rotations.
    /// Guaranteed not to be solved initially.
    /// </summary>
    public static void Generate(int size, IRobustRandom rng, out byte[] types, out byte[] rotations)
    {
        GenerateWithSolution(size, rng, out types, out rotations, out _);
    }

    private static void BuildPath(int size, List<int> path, out byte[] types, out byte[] rotations)
    {
        types = new byte[size * size];
        rotations = new byte[size * size];
        for (var k = 0; k < path.Count; k++)
        {
            var i = path[k];
            // Entry side: A feeds from the west for the first tile.
            var inDir = k == 0 ? W : DirBetween(i, path[k - 1], size);
            var outDir = k == path.Count - 1 ? E : DirBetween(i, path[k + 1], size);
            FitTile((byte) (inDir | outDir), out types[i], out rotations[i]);
        }
    }

    private static void FillDecoys(byte[] types, List<int> path, int size, IRobustRandom rng)
    {
        var onPath = new bool[size * size];
        foreach (var i in path)
            onPath[i] = true;
        for (var i = 0; i < types.Length; i++)
        {
            if (onPath[i])
                continue;
            var r = rng.Next(100);
            // No empty tiles: every cell holds a pipe.
            types[i] = r < 38 ? TypeStraight : r < 80 ? TypeBend : r < 95 ? TypeT : TypeCross;
        }
    }

    /// <summary>
    /// Same as <see cref="Generate"/> but also returns a rotation array that solves the puzzle (for tests / debugging).
    /// </summary>
    public static void GenerateWithSolution(int size, IRobustRandom rng, out byte[] types, out byte[] rotations, out byte[] solution)
    {
        var path = RandomPath(size, rng);
        BuildPath(size, path, out types, out solution);
        FillDecoys(types, path, size, rng);
        rotations = (byte[]) solution.Clone();
        Scramble(size, types, rotations, rng, path);
    }

    /// <summary>Randomises all rotations; re-rolls so the result is not already solved.</summary>
    public static void Scramble(int size, byte[] types, byte[] rotations, IRobustRandom rng, IReadOnlyList<int>? path = null)
    {
        for (var attempt = 0; attempt < 32; attempt++)
        {
            for (var i = 0; i < rotations.Length; i++)
                rotations[i] = (byte) rng.Next(4);
            if (!IsSolved(size, types, rotations))
                return;
        }
        // Fallback: force-break by rotating the first tile off-axis.
        rotations[0] = (byte) ((rotations[0] + 1) & 3);
    }

    private static byte DirBetween(int from, int to, int size)
    {
        var dx = to % size - from % size;
        var dy = to / size - from / size;
        return dx == 1 ? E : dx == -1 ? W : dy == 1 ? S : N;
    }

    private static void FitTile(byte need, out byte type, out byte rot)
    {
        foreach (var t in new[] { TypeStraight, TypeBend })
        {
            for (byte r = 0; r < 4; r++)
            {
                if (Mask(t, r) == need)
                {
                    type = t;
                    rot = r;
                    return;
                }
            }
        }
        throw new InvalidOperationException($"No tile for mask {need}");
    }

    /// <summary>Randomised DFS self-avoiding path from (0,0) to (size-1,size-1).</summary>
    private static List<int> RandomPath(int size, IRobustRandom rng)
    {
        var goal = size * size - 1;
        var visited = new bool[size * size];
        var path = new List<int> { 0 };
        var orders = new Stack<byte[]>();
        visited[0] = true;
        orders.Push(Shuffled(rng));

        while (path.Count > 0)
        {
            var cur = path[^1];
            if (cur == goal)
                return path;

            var order = orders.Peek();
            var advanced = false;
            for (var n = 0; n < order.Length; n++)
            {
                var d = order[n];
                if (d == 0)
                    continue;
                order[n] = 0; // consume
                var (dx, dy) = Delta(d);
                int nx = cur % size + dx, ny = cur / size + dy;
                if (nx < 0 || ny < 0 || nx >= size || ny >= size)
                    continue;
                var ni = ny * size + nx;
                if (visited[ni])
                    continue;
                visited[ni] = true;
                path.Add(ni);
                orders.Push(Shuffled(rng));
                advanced = true;
                break;
            }

            if (!advanced)
            {
                // Dead end: backtrack. Keep it visited to avoid re-exploring.
                path.RemoveAt(path.Count - 1);
                orders.Pop();
            }
        }

        // Unreachable on an open grid, but keep a safe L-shaped fallback.
        var fallback = new List<int>();
        for (var x = 0; x < size; x++) fallback.Add(x);
        for (var y = 1; y < size; y++) fallback.Add(y * size + size - 1);
        return fallback;
    }

    private static byte[] Shuffled(IRobustRandom rng)
    {
        var a = (byte[]) Dirs.Clone();
        for (var i = a.Length - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (a[i], a[j]) = (a[j], a[i]);
        }
        return a;
    }
}
