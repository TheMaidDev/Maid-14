using Content.Shared._Maid.Hacking;
using NUnit.Framework;
using Robust.Shared.Random;

namespace Content.Tests.Shared._Maid.Hacking;

[TestFixture]
public sealed class PipePuzzleTest
{
    [Test]
    public void StraightLineSolved()
    {
        // Path: (0,0) horizontal straight -> (1,0) bend W|S -> (1,1) bend N|E (exits east).
        var types = new byte[] { PipePuzzle.TypeStraight, PipePuzzle.TypeBend, PipePuzzle.TypeEmpty, PipePuzzle.TypeBend };
        Assert.That(PipePuzzle.Mask(PipePuzzle.TypeStraight, 1), Is.EqualTo(PipePuzzle.E | PipePuzzle.W));
        Assert.That(PipePuzzle.Mask(PipePuzzle.TypeBend, 2), Is.EqualTo(PipePuzzle.S | PipePuzzle.W));
        Assert.That(PipePuzzle.Mask(PipePuzzle.TypeBend, 0), Is.EqualTo(PipePuzzle.N | PipePuzzle.E));
        var rots = new byte[] { 1, 2, 0, 0 };
        Assert.That(PipePuzzle.IsSolved(2, types, rots), Is.True);
        rots[1] = 0;
        Assert.That(PipePuzzle.IsSolved(2, types, rots), Is.False);
    }

    [Test]
    public void BadLengthNotSolved()
    {
        Assert.That(PipePuzzle.IsSolved(2, new byte[3], new byte[3]), Is.False);
    }

    [Test]
    public void GeneratedPuzzles([Values(6, 10, 15)] int size)
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var rng = new RobustRandom();
            rng.SetSeed(seed);
            PipePuzzle.GenerateWithSolution(size, rng, out var types, out var rots, out var solution);

            Assert.That(types, Has.Length.EqualTo(size * size));
            Assert.That(rots, Has.Length.EqualTo(size * size));
            Assert.That(types, Has.None.EqualTo(PipePuzzle.TypeEmpty), $"seed {seed} has empty tile");
            Assert.That(PipePuzzle.IsSolved(size, types, rots), Is.False, $"seed {seed} generated solved");
            Assert.That(PipePuzzle.IsSolved(size, types, solution), Is.True, $"seed {seed} unsolvable");
        }
    }
}
