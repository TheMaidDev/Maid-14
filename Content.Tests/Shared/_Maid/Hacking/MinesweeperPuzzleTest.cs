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
        var flags = new bool[size * size];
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
        Assert.That(MinesweeperPuzzle.Reveal(size, mines, revealed, new bool[size * size], mine % size, mine / size), Is.True);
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
        var flags = new bool[size * size];
        flags[0] = true;
        MinesweeperPuzzle.Reveal(size, mines, revealed, flags, 0, 0);
        Assert.That(revealed[0], Is.False);
        Assert.That(MinesweeperPuzzle.IsSolved(size, mines, new bool[3]), Is.False);
    }
}
