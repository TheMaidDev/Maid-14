namespace Content.Shared._Maid.Hacking;

/// <summary>
/// Minesweeper logic shared by server (verification) and client (play).
/// Grid is row-major (index = y * size + x). Mines are placed deterministically from a seed
/// after the first click, keeping the clicked cell and its neighbours safe.
/// </summary>
public static class MinesweeperPuzzle
{
    // Cell encoding in HackBuiState.Cells: 0..8 = revealed number, then the markers below.
    public const byte CellCovered = 9, CellFlag = 10, CellQuestion = 11, CellMine = 12, CellHitMine = 13, CellWrongFlag = 14;

    public const byte ActionReveal = 0, ActionMark = 1, ActionChord = 2;

    public static int SizeFor(HackDifficulty d) => d switch
    {
        HackDifficulty.Easy => 8,
        HackDifficulty.Medium => 12,
        _ => 16,
    };

    public static int MinesFor(HackDifficulty d) => d switch
    {
        HackDifficulty.Easy => 10,
        HackDifficulty.Medium => 24,
        _ => 40,
    };

    public static float DefaultTime(HackDifficulty d) => d switch
    {
        HackDifficulty.Easy => 90f,
        HackDifficulty.Medium => 180f,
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
