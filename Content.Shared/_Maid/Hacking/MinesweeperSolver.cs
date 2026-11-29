namespace Content.Shared._Maid.Hacking;

/// <summary>
/// Logical Minesweeper solver used to guarantee boards that need no guessing.
/// It only applies deductions a player can make from the visible numbers
/// (single-cell rule and the subset rule), never a guess.
/// </summary>
public static class MinesweeperSolver
{
    /// <summary>
    /// True if, after the first reveal at (startX, startY), every safe cell can be opened by pure logic.
    /// </summary>
    public static bool IsSolvable(int size, IReadOnlyList<bool> mines, int startX, int startY)
    {
        var total = size * size;
        var revealed = new bool[total];
        var marks = new byte[total]; // never set: deduced mines are tracked separately
        var deduced = new bool[total];

        if (mines[startY * size + startX])
            return false;
        MinesweeperPuzzle.Reveal(size, mines, revealed, marks, startX, startY);

        var safeTotal = 0;
        foreach (var m in mines)
        {
            if (!m)
                safeTotal++;
        }

        while (true)
        {
            var constraints = BuildConstraints(size, mines, revealed, deduced);
            var progress = ApplySingle(size, mines, revealed, marks, deduced, constraints);
            if (!progress)
                progress = ApplySubset(size, mines, revealed, marks, deduced, constraints);
            if (!progress)
                break;
        }

        var opened = 0;
        foreach (var r in revealed)
        {
            if (r)
                opened++;
        }

        return opened == safeTotal;
    }

    private sealed class Constraint
    {
        public int X, Y;
        public List<int> Cells = new();
        public int Remaining;
    }

    private static List<Constraint> BuildConstraints(int size, IReadOnlyList<bool> mines, bool[] revealed, bool[] deduced)
    {
        var list = new List<Constraint>();
        for (var i = 0; i < revealed.Length; i++)
        {
            if (!revealed[i])
                continue;
            var x = i % size;
            var y = i / size;
            var number = MinesweeperPuzzle.Neighbours(size, mines, x, y);
            if (number == 0)
                continue;

            var c = new Constraint { X = x, Y = y, Remaining = number };
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = x + dx;
                var ny = y + dy;
                if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= size || ny >= size)
                    continue;
                var ni = ny * size + nx;
                if (deduced[ni])
                    c.Remaining--;
                else if (!revealed[ni])
                    c.Cells.Add(ni);
            }

            if (c.Cells.Count > 0)
            {
                c.Cells.Sort();
                list.Add(c);
            }
        }

        return list;
    }

    private static bool ApplySingle(int size, IReadOnlyList<bool> mines, bool[] revealed, byte[] marks, bool[] deduced,
        List<Constraint> constraints)
    {
        var progress = false;
        foreach (var c in constraints)
        {
            if (c.Remaining == 0)
            {
                foreach (var cell in c.Cells)
                    progress |= Open(size, mines, revealed, marks, deduced, cell);
            }
            else if (c.Remaining == c.Cells.Count)
            {
                foreach (var cell in c.Cells)
                {
                    if (!deduced[cell])
                    {
                        deduced[cell] = true;
                        progress = true;
                    }
                }
            }
        }

        return progress;
    }

    private static bool ApplySubset(int size, IReadOnlyList<bool> mines, bool[] revealed, byte[] marks, bool[] deduced,
        List<Constraint> constraints)
    {
        var progress = false;
        for (var a = 0; a < constraints.Count; a++)
        {
            var ca = constraints[a];
            for (var b = 0; b < constraints.Count; b++)
            {
                var cb = constraints[b];
                if (a == b || ca.Cells.Count >= cb.Cells.Count)
                    continue;
                if (Math.Abs(ca.X - cb.X) > 2 || Math.Abs(ca.Y - cb.Y) > 2)
                    continue;
                if (!IsSubset(ca.Cells, cb.Cells))
                    continue;

                var diffMines = cb.Remaining - ca.Remaining;
                var diff = new List<int>();
                foreach (var cell in cb.Cells)
                {
                    if (!ca.Cells.Contains(cell))
                        diff.Add(cell);
                }

                if (diffMines == 0)
                {
                    foreach (var cell in diff)
                        progress |= Open(size, mines, revealed, marks, deduced, cell);
                }
                else if (diffMines == diff.Count)
                {
                    foreach (var cell in diff)
                    {
                        if (!deduced[cell])
                        {
                            deduced[cell] = true;
                            progress = true;
                        }
                    }
                }

                if (progress)
                    return true;
            }
        }

        return progress;
    }

    private static bool IsSubset(List<int> small, List<int> big)
    {
        var j = 0;
        foreach (var v in small)
        {
            while (j < big.Count && big[j] < v)
                j++;
            if (j >= big.Count || big[j] != v)
                return false;
            j++;
        }

        return true;
    }

    private static bool Open(int size, IReadOnlyList<bool> mines, bool[] revealed, byte[] marks, bool[] deduced, int cell)
    {
        if (revealed[cell] || deduced[cell])
            return false;
        MinesweeperPuzzle.Reveal(size, mines, revealed, marks, cell % size, cell / size);
        return true;
    }
}
