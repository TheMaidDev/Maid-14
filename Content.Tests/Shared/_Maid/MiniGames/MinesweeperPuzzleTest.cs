using System;
using System.Collections.Generic;
using System.Linq;
using Content.Shared._Maid.MiniGames;
using NUnit.Framework;

namespace Content.Tests.Shared._Maid.MiniGames;

[TestFixture]
public sealed class MinesweeperPuzzleTest
{
    [Test]
    public void GenerateIsDeterministicAndSafeAroundFirstClick()
    {
        var a = MinesweeperPuzzle.Generate(8, 10, 1234, 3, 3);
        var b = MinesweeperPuzzle.Generate(8, 10, 1234, 3, 3);
        Assert.That(a, Is.EqualTo(b));
        Assert.That(a.Count(m => m), Is.EqualTo(10));
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
            Assert.That(a[(3 + dy) * 8 + 3 + dx], Is.False);
    }

    [Test]
    public void FloodFillAndWin()
    {
        const int size = 8;
        var mines = MinesweeperPuzzle.Generate(size, 10, 42, 0, 0);
        var revealed = new bool[size * size];
        var flags = new byte[size * size];
        Assert.That(MinesweeperPuzzle.Reveal(size, mines, revealed, flags, 0, 0), Is.False);
        Assert.That(revealed[0], Is.True);
        Assert.That(MinesweeperPuzzle.IsSolved(size, mines, revealed), Is.False);

        for (var i = 0; i < mines.Length; i++)
        {
            if (!mines[i])
                MinesweeperPuzzle.Reveal(size, mines, revealed, flags, i % size, i / size);
        }

        Assert.That(MinesweeperPuzzle.IsSolved(size, mines, revealed), Is.True);
    }

    [Test]
    public void RevealingMineIsReportedAndNotSolved()
    {
        const int size = 8;
        var mines = MinesweeperPuzzle.Generate(size, 10, 7, 0, 0);
        var mine = Array.IndexOf(mines, true);
        var revealed = new bool[size * size];
        Assert.That(MinesweeperPuzzle.Reveal(size, mines, revealed, new byte[size * size], mine % size, mine / size), Is.True);
        Assert.That(MinesweeperPuzzle.IsSolved(size, mines, revealed), Is.False);
    }

    [Test]
    public void TooManyMinesAreClampedAndCornerClickIsSafe()
    {
        var m = MinesweeperPuzzle.Generate(4, 100, 5, 0, 0);
        // 4x4 minus the 2x2 safe area at the corner.
        Assert.That(m.Count(x => x), Is.EqualTo(12));
        Assert.That(m[0] || m[1] || m[4] || m[5], Is.False);
    }

    [Test]
    public void FlaggedCellsAreNotRevealedAndBadLengthIsNotSolved()
    {
        const int size = 4;
        var mines = MinesweeperPuzzle.Generate(size, 3, 9, 0, 0);
        var revealed = new bool[size * size];
        var flags = new byte[size * size];
        flags[0] = 1;
        MinesweeperPuzzle.Reveal(size, mines, revealed, flags, 0, 0);
        Assert.That(revealed[0], Is.False);
        Assert.That(MinesweeperPuzzle.IsSolved(size, mines, new bool[3]), Is.False);
    }

    /// <summary>A revealed number with a mine next to it and a covered safe neighbour; false if the board has none.</summary>
    private static bool FindChordCandidate(int size, bool[] mines, bool[] revealed, out int x, out int y)
    {
        for (var i = 0; i < revealed.Length; i++)
        {
            x = i % size;
            y = i / size;
            if (!revealed[i] || mines[i] || MinesweeperPuzzle.Neighbours(size, mines, x, y) == 0)
                continue;

            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = x + dx;
                var ny = y + dy;
                if (nx >= 0 && ny >= 0 && nx < size && ny < size && !revealed[ny * size + nx] && !mines[ny * size + nx])
                    return true;
            }
        }

        x = y = -1;
        return false;
    }

    [Test]
    public void ChordNeedsMatchingFlagsAndOpensNeighbours()
    {
        const int size = 8;
        var mines = MinesweeperPuzzle.Generate(size, 10, 3, 0, 0);
        var revealed = new bool[size * size];
        var marks = new byte[size * size];
        MinesweeperPuzzle.Reveal(size, mines, revealed, marks, 0, 0);
        Assert.That(FindChordCandidate(size, mines, revealed, out var x, out var y), Is.True, "no suitable number found");

        // No flags: chord does nothing.
        var before = (bool[]) revealed.Clone();
        Assert.That(MinesweeperPuzzle.Chord(size, mines, revealed, marks, x, y), Is.False);
        Assert.That(revealed, Is.EqualTo(before));

        // One flag short of the number: still nothing (partial flags do not count).
        var neighbourMines = new List<int>();
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var nx = x + dx;
            var ny = y + dy;
            if (nx >= 0 && ny >= 0 && nx < size && ny < size && mines[ny * size + nx])
                neighbourMines.Add(ny * size + nx);
        }

        if (neighbourMines.Count > 1)
        {
            marks[neighbourMines[0]] = 1;
            Assert.That(MinesweeperPuzzle.Chord(size, mines, revealed, marks, x, y), Is.False);
            Assert.That(revealed, Is.EqualTo(before));
        }

        // Flag exactly the neighbouring mines: no mine hit, and every other neighbour is now open.
        foreach (var mine in neighbourMines)
            marks[mine] = 1;

        Assert.That(MinesweeperPuzzle.Chord(size, mines, revealed, marks, x, y), Is.False);
        Assert.That(revealed.Count(r => r), Is.GreaterThan(before.Count(r => r)));
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var nx = x + dx;
            var ny = y + dy;
            if (nx >= 0 && ny >= 0 && nx < size && ny < size && !mines[ny * size + nx])
                Assert.That(revealed[ny * size + nx], Is.True, $"neighbour {nx},{ny} stayed covered");
        }

        foreach (var mine in neighbourMines)
            Assert.That(revealed[mine], Is.False);
    }

    [Test]
    public void ChordWithWrongFlagHitsAMine()
    {
        const int size = 8;
        var mines = MinesweeperPuzzle.Generate(size, 10, 3, 0, 0);
        var revealed = new bool[size * size];
        var marks = new byte[size * size];
        MinesweeperPuzzle.Reveal(size, mines, revealed, marks, 0, 0);
        Assert.That(FindChordCandidate(size, mines, revealed, out var x, out var y), Is.True, "no suitable number found");

        // As many flags as the number says, but on the wrong cells: the real mine around gets opened.
        var needed = MinesweeperPuzzle.Neighbours(size, mines, x, y);
        for (var dy = -1; dy <= 1 && needed > 0; dy++)
        for (var dx = -1; dx <= 1 && needed > 0; dx++)
        {
            var nx = x + dx;
            var ny = y + dy;
            if (nx >= 0 && ny >= 0 && nx < size && ny < size && !revealed[ny * size + nx] && !mines[ny * size + nx])
            {
                marks[ny * size + nx] = 1;
                needed--;
            }
        }

        if (needed > 0)
            Assert.Ignore("not enough covered safe neighbours to place wrong flags on this board");

        Assert.That(MinesweeperPuzzle.Chord(size, mines, revealed, marks, x, y), Is.True);
    }

    [Test]
    public void ToCellsHidesMinesUntilLost()
    {
        const int size = 4;
        var mines = MinesweeperPuzzle.Generate(size, 3, 11, 0, 0);
        var revealed = new bool[size * size];
        var marks = new byte[size * size];
        var hidden = MinesweeperPuzzle.ToCells(size, mines, revealed, marks, false, -1);
        Assert.That(hidden.All(c => c == MinesweeperPuzzle.CellCovered), Is.True);

        var mine = Array.IndexOf(mines, true);
        var shown = MinesweeperPuzzle.ToCells(size, mines, revealed, marks, true, mine);
        Assert.That(shown[mine], Is.EqualTo(MinesweeperPuzzle.CellHitMine));
        Assert.That(shown.Count(c => c == MinesweeperPuzzle.CellMine), Is.EqualTo(2));
    }

    [Test]
    public void SolverRejectsClassicFiftyFifty()
    {
        // Plain random boards must sometimes need a guess, otherwise the solver would be meaningless.
        var unsolvable = 0;
        for (var seed = 0; seed < 200; seed++)
        {
            var m = MinesweeperPuzzle.Generate(12, 24, seed, 6, 6);
            if (!MinesweeperSolver.IsSolvable(12, m, 6, 6))
                unsolvable++;
        }

        Assert.That(unsolvable, Is.GreaterThan(0), "random boards should sometimes require a guess");
    }

    [TestCase(8, 10)]
    [TestCase(12, 24)]
    [TestCase(16, 40)]
    public void NoGuessBoardsAreSolvableAndFast(int size, int mines)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var seed = 1; seed <= 20; seed++)
        {
            var fx = seed % size;
            var fy = (seed * 7) % size;
            var m = MinesweeperPuzzle.GenerateNoGuess(size, mines, seed, fx, fy);
            Assert.That(m.Count(x => x), Is.EqualTo(mines));
            Assert.That(MinesweeperSolver.IsSolvable(size, m, fx, fy), Is.True, $"seed {seed}");
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = fx + dx;
                var ny = fy + dy;
                if (nx >= 0 && ny >= 0 && nx < size && ny < size)
                    Assert.That(m[ny * size + nx], Is.False);
            }
        }

        TestContext.Out.WriteLine($"{size}x{size}/{mines}: 20 boards in {watch.ElapsedMilliseconds} ms");
    }

    [TestCase(8, 10)]
    [TestCase(12, 24)]
    [TestCase(16, 40)]
    public void FiftyFiftyBoardsHaveExactlyOneForcedGuess(int size, int mines)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var seed = 1; seed <= 20; seed++)
        {
            var fx = seed % size;
            var fy = (seed * 7) % size;
            var m = MinesweeperPuzzle.GenerateFiftyFifty(size, mines, seed, fx, fy, out var a, out var b);
            Assert.That(m.Count(x => x), Is.EqualTo(mines), $"seed {seed}");
            Assert.That(a, Is.Not.EqualTo(-1), $"seed {seed}: no pattern placed");
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = fx + dx;
                var ny = fy + dy;
                if (nx >= 0 && ny >= 0 && nx < size && ny < size)
                    Assert.That(m[ny * size + nx], Is.False);
            }

            // The pair is a true 50/50: swapping the mine changes no visible number and not the mine count.
            Assert.That(MinesweeperSolver.IsFiftyFifty(size, m, a, b), Is.True, $"seed {seed}");
            var swapped = (bool[]) m.Clone();
            (swapped[a], swapped[b]) = (swapped[b], swapped[a]);
            for (var i = 0; i < m.Length; i++)
            {
                if (i == a || i == b || m[i])
                    continue;
                Assert.That(MinesweeperPuzzle.Neighbours(size, swapped, i % size, i / size),
                    Is.EqualTo(MinesweeperPuzzle.Neighbours(size, m, i % size, i / size)), $"seed {seed}, cell {i}");
            }

            // Logic opens every safe cell except the safe one of the pair, on both versions of the board.
            var safeOfPair = m[a] ? b : a;
            Assert.That(MinesweeperSolver.UnopenedSafeCells(size, m, fx, fy), Is.EqualTo(new[] { safeOfPair }), $"seed {seed}");
            Assert.That(MinesweeperSolver.UnopenedSafeCells(size, swapped, fx, fy), Is.EqualTo(new[] { safeOfPair == a ? b : a }));
            Assert.That(MinesweeperSolver.IsSolvable(size, m, fx, fy), Is.False);
        }

        TestContext.Out.WriteLine($"50/50 {size}x{size}/{mines}: 20 boards in {watch.ElapsedMilliseconds} ms");
    }

    [Test]
    public void FiftyFiftyIsDeterministic()
    {
        var a = MinesweeperPuzzle.GenerateFiftyFifty(12, 24, 99, 5, 5, out var a1, out var b1);
        var b = MinesweeperPuzzle.GenerateFiftyFifty(12, 24, 99, 5, 5, out var a2, out var b2);
        Assert.That(a, Is.EqualTo(b));
        Assert.That((a1, b1), Is.EqualTo((a2, b2)));
    }

    [Test]
    public void IsFiftyFiftyRejectsDistinguishablePairs()
    {
        // 4x4, mine at (0,0) only: (1,0) is safe, and (2,0)/(2,1) see (1,0) but not (0,0).
        const int size = 4;
        var m = new bool[size * size];
        m[0] = true;
        Assert.That(MinesweeperSolver.IsFiftyFifty(size, m, 0, 1), Is.False);
        // Walls of mines at (2,0) and (2,1) make the corner pair a true 50/50.
        m[2] = true;
        m[6] = true;
        Assert.That(MinesweeperSolver.IsFiftyFifty(size, m, 0, 1), Is.True);
        Assert.That(MinesweeperSolver.IsFiftyFifty(size, m, 0, 2), Is.False);
    }

    [Test]
    public void ExplosionOrderStartsAtHitAndGoesOutwards()
    {
        const int size = 5;
        var cells = Enumerable.Repeat(MinesweeperPuzzle.CellCovered, size * size).ToArray();
        cells[12] = MinesweeperPuzzle.CellHitMine; // centre
        cells[0] = MinesweeperPuzzle.CellMine; // corner, far
        cells[13] = MinesweeperPuzzle.CellFlag; // correctly flagged mine, next to the hit
        cells[7] = MinesweeperPuzzle.CellMine; // next to the hit
        cells[3] = MinesweeperPuzzle.CellWrongFlag; // not a mine
        Assert.That(MinesweeperPuzzle.ExplosionOrder(size, cells), Is.EqualTo(new[] { 12, 7, 13, 0 }));
    }

    [TestCase(1)]
    [TestCase(10)]
    [TestCase(40)]
    [TestCase(200)]
    public void ExplosionSequenceFitsTheLossDisplayTime(int count)
    {
        var interval = MinesweeperPuzzle.ExplosionInterval(count);
        Assert.That(interval, Is.LessThanOrEqualTo(MinesweeperPuzzle.ExplosionMaxInterval));
        var total = interval * (count - 1) + MinesweeperPuzzle.ExplosionDuration;
        Assert.That(total, Is.LessThan(MiniGameBuiState.LossDisplayTime.TotalSeconds));
    }
}
