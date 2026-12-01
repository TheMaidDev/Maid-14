using System;
using System.Collections.Generic;
using Content.Shared._Maid.MiniGames;
using NUnit.Framework;
using Robust.Shared.Random;

namespace Content.Tests.Shared._Maid.MiniGames;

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
    public void CustomEndsSolved()
    {
        // 2x2, A enters (1,0) from the north, B leaves (0,1) through the south:
        // (1,0) bend N|W -> (0,0) bend E|S -> (0,1) straight N|S.
        var types = new byte[] { PipePuzzle.TypeBend, PipePuzzle.TypeBend, PipePuzzle.TypeStraight, PipePuzzle.TypeCross };
        var ends = new PipeEnds(1, PipePuzzle.N, 2, PipePuzzle.S);
        Assert.That(ends.IsValid(2), Is.True);
        Assert.That(PipePuzzle.Mask(PipePuzzle.TypeBend, 3), Is.EqualTo(PipePuzzle.N | PipePuzzle.W));
        Assert.That(PipePuzzle.Mask(PipePuzzle.TypeBend, 1), Is.EqualTo(PipePuzzle.E | PipePuzzle.S));
        var rots = new byte[] { 1, 3, 0, 0 };
        Assert.That(PipePuzzle.IsSolved(2, types, rots, ends), Is.True);
        // Same board with the default corner ends is not solved (A on the west of (0,0) is closed).
        Assert.That(PipePuzzle.IsSolved(2, types, rots), Is.False);
        rots[2] = 1;
        Assert.That(PipePuzzle.IsSolved(2, types, rots, ends), Is.False);
    }

    [Test]
    public void EndsMustFaceOutward()
    {
        Assert.That(new PipeEnds(0, PipePuzzle.E, 3, PipePuzzle.E).IsValid(2), Is.False);
        Assert.That(new PipeEnds(0, PipePuzzle.N, 3, PipePuzzle.S).IsValid(2), Is.True);
        Assert.That(PipePuzzle.IsSolved(2, new byte[4], new byte[4], new PipeEnds(0, PipePuzzle.E, 3, PipePuzzle.E)), Is.False);
    }

    [Test]
    public void BadLengthNotSolved()
    {
        Assert.That(PipePuzzle.IsSolved(2, new byte[3], new byte[3]), Is.False);
    }

    [Test]
    public void GeneratedPuzzles([Values(6, 10, 15)] int size)
    {
        var sides = new HashSet<byte>();
        var sources = new HashSet<int>();
        for (var seed = 0; seed < 500; seed++)
        {
            var rng = new RobustRandom();
            rng.SetSeed(seed);
            PipePuzzle.GenerateWithSolution(size, rng, out var types, out var rots, out var solution, out var ends);

            Assert.That(types, Has.Length.EqualTo(size * size));
            Assert.That(rots, Has.Length.EqualTo(size * size));
            Assert.That(ends.IsValid(size), Is.True, $"seed {seed} ends off the border: {ends}");
            Assert.That(ends.SourceSide, Is.Not.EqualTo(ends.SinkSide), $"seed {seed} ends on one side");
            Assert.That(ends.Source, Is.Not.EqualTo(ends.Sink), $"seed {seed} source == sink");
            var dist = Math.Abs(ends.Source % size - ends.Sink % size) + Math.Abs(ends.Source / size - ends.Sink / size);
            Assert.That(dist, Is.GreaterThanOrEqualTo(size - 1), $"seed {seed} ends too close: {ends}");
            Assert.That(types, Has.None.EqualTo(PipePuzzle.TypeEmpty), $"seed {seed} has empty tile");
            Assert.That(PipePuzzle.IsSolved(size, types, rots, ends), Is.False, $"seed {seed} generated solved");
            Assert.That(PipePuzzle.IsSolved(size, types, solution, ends), Is.True, $"seed {seed} unsolvable");
            sides.Add(ends.SourceSide);
            sides.Add(ends.SinkSide);
            sources.Add(ends.Source);
        }

        // Variation: every side is used and the source is not pinned to one cell.
        Assert.That(sides, Has.Count.EqualTo(4));
        Assert.That(sources.Count, Is.GreaterThan(size));
    }

    [Test]
    public void ScrambleNeverLeavesSolved()
    {
        // Scrambling a solved board (as the server does on timeout) never leaves it solved.
        var rng = new RobustRandom();
        for (var seed = 0; seed < 200; seed++)
        {
            rng.SetSeed(seed);
            PipePuzzle.GenerateWithSolution(6, rng, out var types, out _, out var solution, out var ends);
            var rots = (byte[]) solution.Clone();
            PipePuzzle.Scramble(6, types, rots, ends, rng);
            Assert.That(PipePuzzle.IsSolved(6, types, rots, ends), Is.False, $"seed {seed}");
        }
    }
}
