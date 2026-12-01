namespace Content.Shared._Maid.MiniGames;

/// <summary>
/// Minesweeper logic shared by server (verification) and client (play).
/// Grid is row-major (index = y * size + x). Mines are placed deterministically from a seed
/// after the first click, keeping the clicked cell and its neighbours safe.
/// </summary>
public static class MinesweeperPuzzle
{
    // Cell encoding in MiniGameBuiState.Cells: 0..8 = revealed number, then the markers below.
    public const byte CellCovered = 9, CellFlag = 10, CellQuestion = 11, CellMine = 12, CellHitMine = 13, CellWrongFlag = 14;

    public const byte ActionReveal = 0, ActionMark = 1, ActionChord = 2;

    public static int SizeFor(MiniGameDifficulty d) => d switch
    {
        MiniGameDifficulty.Easy => 8,
        MiniGameDifficulty.Medium => 12,
        _ => 16,
    };

    public static int MinesFor(MiniGameDifficulty d) => d switch
    {
        MiniGameDifficulty.Easy => 10,
        MiniGameDifficulty.Medium => 24,
        _ => 40,
    };

    public static float DefaultTime(MiniGameDifficulty d) => d switch
    {
        MiniGameDifficulty.Easy => 90f,
        MiniGameDifficulty.Medium => 180f,
        _ => 300f,
    };

    /// <summary>Places mines, never inside the 3x3 area around (safeX, safeY).</summary>
    public static bool[] Generate(int size, int mines, int seed, int safeX, int safeY)
    {
        var result = new bool[size * size];
        var candidates = new List<int>();
        for (var i = 0; i < result.Length; i++)
        {
            var x = i % size;
            var y = i / size;
            if (Math.Abs(x - safeX) <= 1 && Math.Abs(y - safeY) <= 1)
                continue;
            candidates.Add(i);
        }

        // Fisher-Yates driven by a seeded System.Random: identical on client and server.
        var rng = new System.Random(seed);
        for (var i = candidates.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        for (var i = 0; i < Math.Min(mines, candidates.Count); i++)
            result[candidates[i]] = true;
        return result;
    }

    /// <summary>
    /// Like <see cref="Generate"/>, but only returns a layout the player can fully solve by logic from the
    /// first click (no forced 50/50 guesses). Tries seeded candidates in order, so it is deterministic.
    /// Falls back to the last candidate if none is found within <paramref name="maxAttempts"/>.
    /// </summary>
    public static bool[] GenerateNoGuess(int size, int mines, int seed, int safeX, int safeY, int maxAttempts = 3000)
    {
        var rng = new System.Random(seed);
        var layout = Generate(size, mines, seed, safeX, safeY);
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            if (MinesweeperSolver.IsSolvable(size, layout, safeX, safeY))
                return layout;
            layout = Generate(size, mines, rng.Next(), safeX, safeY);
        }

        return layout;
    }

    /// <summary>
    /// 50/50 variant: a layout that is NOT no-guess on purpose. It contains exactly one unavoidable 50/50 on the board
    /// edge (two neighbouring border cells <paramref name="pairA"/>/<paramref name="pairB"/>, one of them a mine, walled
    /// by mines so every number next to one of them is next to both; see <see cref="MinesweeperSolver.IsFiftyFifty"/>),
    /// and everything else is solvable by logic: the solver opens every safe cell except the safe cell of the pair.
    /// Deterministic from the seed. Falls back to the last candidate with the pattern (which may need further guesses)
    /// after <paramref name="maxAttempts"/>, or to <see cref="GenerateNoGuess"/> (pair -1) if the pattern does not fit.
    /// </summary>
    public static bool[] GenerateFiftyFifty(int size, int mines, int seed, int safeX, int safeY, out int pairA, out int pairB,
        int maxAttempts = 3000)
    {
        pairA = pairB = -1;
        var placements = FiftyFiftyPlacements(size, safeX, safeY);
        if (placements.Count == 0)
            return GenerateNoGuess(size, mines, seed, safeX, safeY);

        var rng = new System.Random(seed);
        bool[]? last = null;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            var (a, b) = placements[rng.Next(placements.Count)];
            var layout = BuildFiftyFifty(size, mines, rng, safeX, safeY, a, b);
            if (layout == null)
                continue;

            last = layout;
            pairA = a;
            pairB = b;
            var unopened = MinesweeperSolver.UnopenedSafeCells(size, layout, safeX, safeY);
            if (unopened is { Count: 1 } && (unopened[0] == a || unopened[0] == b))
                return layout;
        }

        if (last != null)
            return last;
        return GenerateNoGuess(size, mines, seed, safeX, safeY);
    }

    /// <summary>Neighbouring border cell pairs whose 50/50 pattern stays clear of the first-click 3x3 area.</summary>
    private static List<(int, int)> FiftyFiftyPlacements(int size, int safeX, int safeY)
    {
        var result = new List<(int, int)>();
        if (size < 4)
            return result;

        for (var k = 0; k < size - 1; k++)
        {
            Add(k, 0, k + 1, 0);
            Add(k, size - 1, k + 1, size - 1);
            Add(0, k, 0, k + 1);
            Add(size - 1, k, size - 1, k + 1);
        }

        return result;

        void Add(int ax, int ay, int bx, int by)
        {
            var a = ay * size + ax;
            var b = by * size + bx;
            for (var i = 0; i < size * size; i++)
            {
                var inPattern = i == a || i == b || MinesweeperSolver.Adjacent(size, i, a) || MinesweeperSolver.Adjacent(size, i, b);
                if (inPattern && Math.Abs(i % size - safeX) <= 1 && Math.Abs(i / size - safeY) <= 1)
                    return;
            }

            result.Add((a, b));
        }
    }

    /// <summary>
    /// One candidate: a random one of a/b is a mine, cells next to only one of them are mines (the walls), cells next
    /// to both stay safe; the remaining mines are shuffled over the free cells. Null if the mines do not fit.
    /// </summary>
    private static bool[]? BuildFiftyFifty(int size, int mines, System.Random rng, int safeX, int safeY, int a, int b)
    {
        var total = size * size;
        var result = new bool[total];
        var fixedCell = new bool[total];
        var placed = 0;
        for (var i = 0; i < total; i++)
        {
            if (Math.Abs(i % size - safeX) <= 1 && Math.Abs(i / size - safeY) <= 1)
                fixedCell[i] = true;

            if (i == a || i == b)
            {
                fixedCell[i] = true;
                continue;
            }

            var nearA = MinesweeperSolver.Adjacent(size, i, a);
            var nearB = MinesweeperSolver.Adjacent(size, i, b);
            if (nearA || nearB)
                fixedCell[i] = true;
            if (nearA != nearB)
            {
                result[i] = true;
                placed++;
            }
        }

        result[rng.Next(2) == 0 ? a : b] = true;
        placed++;
        if (placed > mines)
            return null;

        var candidates = new List<int>();
        for (var i = 0; i < total; i++)
        {
            if (!fixedCell[i])
                candidates.Add(i);
        }

        var remaining = mines - placed;
        if (candidates.Count < remaining)
            return null;

        for (var i = candidates.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        for (var i = 0; i < remaining; i++)
            result[candidates[i]] = true;
        return result;
    }

    // Loss animation (client): mines explode one by one, the hit mine first, then outwards from it.
    /// <summary>Upper bound for the time between two explosions (seconds).</summary>
    public const float ExplosionMaxInterval = 0.25f;
    /// <summary>The last explosion starts at most this long after the first (seconds); large boards explode faster.</summary>
    public const float ExplosionSpread = 1.9f;
    /// <summary>Length of one explosion's visual (seconds).</summary>
    public const float ExplosionDuration = 0.45f;

    /// <summary>
    /// Order in which the mines of a lost board (<see cref="ToCells"/> output) explode: the hit mine first, then the
    /// other mines (correctly flagged ones included) by distance from it.
    /// </summary>
    public static List<int> ExplosionOrder(int size, IReadOnlyList<byte> cells)
    {
        var hit = -1;
        var order = new List<int>();
        for (var i = 0; i < cells.Count; i++)
        {
            if (cells[i] == CellHitMine)
                hit = i;
            else if (cells[i] == CellMine || cells[i] == CellFlag)
                order.Add(i);
        }

        if (hit < 0)
            return order;

        int Dist(int i)
        {
            var dx = i % size - hit % size;
            var dy = i / size - hit / size;
            return dx * dx + dy * dy;
        }

        order.Sort((p, q) => Dist(p) != Dist(q) ? Dist(p).CompareTo(Dist(q)) : p.CompareTo(q));
        order.Insert(0, hit);
        return order;
    }

    /// <summary>Seconds between two explosions for <paramref name="count"/> mines (whole sequence bounded).</summary>
    public static float ExplosionInterval(int count)
    {
        return count <= 1 ? 0f : Math.Min(ExplosionMaxInterval, ExplosionSpread / (count - 1));
    }

    public static int Neighbours(int size, IReadOnlyList<bool> mines, int x, int y)
    {
        var count = 0;
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                    continue;
                var nx = x + dx;
                var ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= size || ny >= size)
                    continue;
                if (mines[ny * size + nx])
                    count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Reveals (x, y) and flood-fills through zero cells. Flagged cells (mark 1) are skipped.
    /// Returns true if a mine was revealed.
    /// </summary>
    public static bool Reveal(int size, IReadOnlyList<bool> mines, bool[] revealed, IReadOnlyList<byte> marks, int x, int y)
    {
        var stack = new Stack<(int, int)>();
        stack.Push((x, y));
        var hit = false;
        while (stack.Count > 0)
        {
            var (cx, cy) = stack.Pop();
            if (cx < 0 || cy < 0 || cx >= size || cy >= size)
                continue;
            var i = cy * size + cx;
            if (revealed[i] || marks[i] == 1)
                continue;
            revealed[i] = true;
            if (mines[i])
            {
                hit = true;
                continue;
            }

            if (Neighbours(size, mines, cx, cy) != 0)
                continue;
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
                stack.Push((cx + dx, cy + dy));
        }

        return hit;
    }

    /// <summary>Win: every safe cell is revealed and no mine is.</summary>
    public static bool IsSolved(int size, IReadOnlyList<bool> mines, IReadOnlyList<bool> revealed)
    {
        if (mines.Count != size * size || revealed.Count != size * size)
            return false;
        for (var i = 0; i < mines.Count; i++)
        {
            if (mines[i] == revealed[i])
                return false;
        }

        return true;
    }

    /// <summary>
    /// Opens the neighbours of a revealed number whose flag count equals it.
    /// Returns true if that revealed a mine. Does nothing if the flag count does not match.
    /// </summary>
    public static bool Chord(int size, IReadOnlyList<bool> mines, bool[] revealed, IReadOnlyList<byte> marks, int x, int y)
    {
        if (!revealed[y * size + x])
            return false;
        var number = Neighbours(size, mines, x, y);
        if (number == 0)
            return false;

        var flags = 0;
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var nx = x + dx;
            var ny = y + dy;
            if ((dx != 0 || dy != 0) && nx >= 0 && ny >= 0 && nx < size && ny < size && marks[ny * size + nx] == 1)
                flags++;
        }

        if (flags != number)
            return false;

        var hit = false;
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var nx = x + dx;
            var ny = y + dy;
            if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= size || ny >= size)
                continue;
            if (Reveal(size, mines, revealed, marks, nx, ny))
                hit = true;
        }

        return hit;
    }

    /// <summary>
    /// Builds the public view of the board sent to clients. Mines are only included when
    /// <paramref name="lost"/> is set (<paramref name="mines"/> may be null before the first click).
    /// </summary>
    public static byte[] ToCells(int size, IReadOnlyList<bool>? mines, IReadOnlyList<bool> revealed, IReadOnlyList<byte> marks,
        bool lost, int hitIndex)
    {
        var cells = new byte[size * size];
        for (var i = 0; i < cells.Length; i++)
        {
            var isMine = mines != null && mines[i];
            if (lost && i == hitIndex)
                cells[i] = CellHitMine;
            else if (lost && isMine && marks[i] != 1)
                cells[i] = CellMine;
            else if (lost && !isMine && marks[i] == 1)
                cells[i] = CellWrongFlag;
            else if (revealed[i])
                cells[i] = mines == null ? (byte) 0 : (byte) Neighbours(size, mines, i % size, i / size);
            else
                cells[i] = marks[i] switch { 1 => CellFlag, 2 => CellQuestion, _ => CellCovered };
        }

        return cells;
    }
}
