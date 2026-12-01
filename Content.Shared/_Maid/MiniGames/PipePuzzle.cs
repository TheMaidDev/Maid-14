using Robust.Shared.Random;

namespace Content.Shared._Maid.MiniGames;

/// <summary>
/// Pipe puzzle logic shared by server (generation / verification) and client (live solved check).
/// Grid is row-major (index = y * size + x), y grows downwards.
/// Source A feeds a border cell from outside the grid (<see cref="PipeEnds.Source"/>, <see cref="PipeEnds.SourceSide"/>);
/// sink B is left through the outer side of another border cell (<see cref="PipeEnds.Sink"/>, <see cref="PipeEnds.SinkSide"/>).
/// </summary>
public static class PipePuzzle
{
    // Direction bit flags, clockwise order.
    public const byte N = 1, E = 2, S = 4, W = 8;

    public const byte TypeEmpty = 0, TypeStraight = 1, TypeBend = 2, TypeT = 3, TypeCross = 4;

    public static int SizeFor(MiniGameDifficulty d) => d switch
    {
        MiniGameDifficulty.Easy => 6,
        MiniGameDifficulty.Medium => 10,
        _ => 15,
    };

    public static float DefaultTime(MiniGameDifficulty d) => d switch
    {
        MiniGameDifficulty.Easy => 60f,
        MiniGameDifficulty.Medium => 120f,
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

    /// <summary>Default ends (old fixed layout): A feeds the west side of (0,0), B leaves the east side of the last cell.</summary>
    public static PipeEnds DefaultEnds(int size) => new(0, W, size * size - 1, E);

    /// <summary>True if a path from A to B exists through connected pipes (default corner ends).</summary>
    public static bool IsSolved(int size, IReadOnlyList<byte> types, IReadOnlyList<byte> rotations)
    {
        return IsSolved(size, types, rotations, DefaultEnds(size));
    }

    /// <summary>True if a path from A to B exists through connected pipes.</summary>
    public static bool IsSolved(int size, IReadOnlyList<byte> types, IReadOnlyList<byte> rotations, PipeEnds ends)
    {
        return Flood(size, types, rotations, ends, null, out _);
    }

    /// <summary>
    /// Flood from source A through connected pipes. Fills <paramref name="connected"/> if given (must be size*size long).
    /// Returns whether sink B is reached; <paramref name="sourceOk"/> tells whether the source tile accepts A at all.
    /// </summary>
    public static bool Flood(int size, IReadOnlyList<byte> types, IReadOnlyList<byte> rotations, PipeEnds ends,
        bool[]? connected, out bool sourceOk)
    {
        sourceOk = false;
        var n = size * size;
        if (size <= 0 || types.Count != n || rotations.Count != n || !ends.IsValid(size))
            return false;

        if ((Mask(types[ends.Source], rotations[ends.Source]) & ends.SourceSide) == 0)
            return false;
        sourceOk = true;

        var visited = connected ?? new bool[n];
        var stack = new Stack<int>();
        stack.Push(ends.Source);
        visited[ends.Source] = true;
        var reached = false;

        while (stack.Count > 0)
        {
            var i = stack.Pop();
            var m = Mask(types[i], rotations[i]);
            if (i == ends.Sink && (m & ends.SinkSide) != 0)
            {
                reached = true;
                if (connected == null)
                    return true;
            }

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

        return reached;
    }

    /// <summary>
    /// Generates a puzzle: random source/sink on the border, a random winding path between them plus random decoy tiles,
    /// then scrambles rotations. Guaranteed not to be solved initially.
    /// </summary>
    public static void Generate(int size, IRobustRandom rng, out byte[] types, out byte[] rotations, out PipeEnds ends)
    {
        GenerateWithSolution(size, rng, out types, out rotations, out _, out ends);
    }

    /// <summary>
    /// Picks source A and sink B on two different sides of the grid, each on a random border cell, at least
    /// <c>size - 1</c> steps apart (Manhattan) so the path is never trivial.
    /// </summary>
    public static PipeEnds RandomEnds(int size, IRobustRandom rng)
    {
        if (size < 2)
            return DefaultEnds(Math.Max(size, 1));

        for (var attempt = 0; attempt < 64; attempt++)
        {
            var srcSide = Dirs[rng.Next(4)];
            var sinkSide = Dirs[rng.Next(4)];
            if (sinkSide == srcSide)
                continue;
            var src = BorderCell(size, srcSide, rng.Next(size));
            var sink = BorderCell(size, sinkSide, rng.Next(size));
            var dist = Math.Abs(src % size - sink % size) + Math.Abs(src / size - sink / size);
            if (dist >= size - 1)
                return new PipeEnds(src, srcSide, sink, sinkSide);
        }

        return DefaultEnds(size);
    }

    /// <summary>Cell on the border facing <paramref name="side"/>, at position <paramref name="pos"/> along that side.</summary>
    private static int BorderCell(int size, byte side, int pos) => side switch
    {
        N => pos,
        S => (size - 1) * size + pos,
        W => pos * size,
        _ => pos * size + size - 1,
    };

    private static void BuildPath(int size, List<int> path, PipeEnds ends, out byte[] types, out byte[] rotations)
    {
        types = new byte[size * size];
        rotations = new byte[size * size];
        for (var k = 0; k < path.Count; k++)
        {
            var i = path[k];
            // Entry side: A feeds the first tile from outside the grid; B leaves the last one.
            var inDir = k == 0 ? ends.SourceSide : DirBetween(i, path[k - 1], size);
            var outDir = k == path.Count - 1 ? ends.SinkSide : DirBetween(i, path[k + 1], size);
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
    public static void GenerateWithSolution(int size, IRobustRandom rng, out byte[] types, out byte[] rotations,
        out byte[] solution, out PipeEnds ends)
    {
        ends = RandomEnds(size, rng);
        var path = RandomPath(size, ends.Source, ends.Sink, rng);
        BuildPath(size, path, ends, out types, out solution);
        FillDecoys(types, path, size, rng);
        rotations = (byte[]) solution.Clone();
        Scramble(size, types, rotations, ends, rng);
    }

    /// <summary>Randomises all rotations; re-rolls so the result is not already solved.</summary>
    public static void Scramble(int size, byte[] types, byte[] rotations, PipeEnds ends, IRobustRandom rng)
    {
        for (var attempt = 0; attempt < 32; attempt++)
        {
            for (var i = 0; i < rotations.Length; i++)
                rotations[i] = (byte) rng.Next(4);
            if (!IsSolved(size, types, rotations, ends))
                return;
        }

        // Fallback: turn the source tile until it no longer accepts A (always possible for straight/bend path tiles).
        if (!ends.IsValid(size) || types.Length != size * size)
            return;
        for (var r = 0; r < 4 && IsSolved(size, types, rotations, ends); r++)
            rotations[ends.Source] = (byte) ((rotations[ends.Source] + 1) & 3);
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

    /// <summary>Randomised DFS self-avoiding path from <paramref name="start"/> to <paramref name="goal"/>.</summary>
    private static List<int> RandomPath(int size, int start, int goal, IRobustRandom rng)
    {
        var visited = new bool[size * size];
        var path = new List<int> { start };
        var orders = new Stack<byte[]>();
        visited[start] = true;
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

        // Unreachable on an open grid, but keep a safe L-shaped fallback (horizontal leg, then vertical).
        var fallback = new List<int>();
        int sx = start % size, sy = start / size, gx = goal % size, gy = goal / size;
        for (var x = sx; x != gx; x += Math.Sign(gx - sx))
            fallback.Add(sy * size + x);
        for (var y = sy; y != gy; y += Math.Sign(gy - sy))
            fallback.Add(y * size + gx);
        fallback.Add(goal);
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

/// <summary>
/// Where source A enters and sink B leaves the pipe grid: a border cell index plus the outer side (direction flag of
/// <see cref="PipePuzzle"/>) that faces out of the grid.
/// </summary>
public readonly record struct PipeEnds(int Source, byte SourceSide, int Sink, byte SinkSide)
{
    public bool IsValid(int size)
    {
        return size > 0 && Source >= 0 && Source < size * size && Sink >= 0 && Sink < size * size
               && Faces(size, Source, SourceSide) && Faces(size, Sink, SinkSide);
    }

    /// <summary>True if <paramref name="side"/> of cell <paramref name="i"/> faces out of the grid.</summary>
    public static bool Faces(int size, int i, byte side)
    {
        int x = i % size, y = i / size;
        return side switch
        {
            PipePuzzle.N => y == 0,
            PipePuzzle.S => y == size - 1,
            PipePuzzle.W => x == 0,
            PipePuzzle.E => x == size - 1,
            _ => false,
        };
    }
}
