using System;
using System.Linq;
using Content.Shared._Maid.Hacking;
using NUnit.Framework;

namespace Content.Tests.Shared._Maid.Hacking;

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

    [Test]
    public void ChordNeedsMatchingFlagsAndOpensNeighbours()
    {
        const int size = 8;
        var mines = MinesweeperPuzzle.Generate(size, 10, 3, 0, 0);
        var revealed = new bool[size * size];
        var marks = new byte[size * size];
        MinesweeperPuzzle.Reveal(size, mines, revealed, marks, 0, 0);

        // Find a revealed number with at least one covered safe neighbour.
        for (var i = 0; i < revealed.Length; i++)
        {
            var x = i % size;
            var y = i / size;
            var n = MinesweeperPuzzle.Neighbours(size, mines, x, y);
            if (!revealed[i] || n == 0)
                continue;

            // No flags: chord does nothing.
            var before = (bool[]) revealed.Clone();
            Assert.That(MinesweeperPuzzle.Chord(size, mines, revealed, marks, x, y), Is.False);
            Assert.That(revealed, Is.EqualTo(before));

            // Flag exactly the neighbouring mines: chord opens the rest, no mine hit.
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = x + dx;
                var ny = y + dy;
                if (nx >= 0 && ny >= 0 && nx < size && ny < size && mines[ny * size + nx])
                    marks[ny * size + nx] = 1;
            }

            Assert.That(MinesweeperPuzzle.Chord(size, mines, revealed, marks, x, y), Is.False);
            return;
        }

        Assert.Fail("no suitable number found");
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
}
