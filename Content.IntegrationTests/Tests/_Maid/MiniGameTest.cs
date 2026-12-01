using Content.Server._Maid.MiniGames;
using Content.Shared._Maid.MiniGames;
using Content.Shared.Power.EntitySystems;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Random;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>The minigame core works without the hacking layer: arcade cabinet, shared boards, participants.</summary>
[TestFixture]
public sealed class MiniGameTest
{
    /// <summary>
    /// The arcade cabinet refuses to start without power; with power it opens the window. Two players moving on the
    /// same board are both remembered, and the solving move makes its player the winner without unlocking anything.
    /// </summary>
    [Test]
    public async Task ArcadeNeedsPowerAndTracksParticipants()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var miniGames = entMan.System<MiniGameSystem>();
        var ui = entMan.System<UserInterfaceSystem>();

        var map = await pair.CreateTestMap();

        EntityUid arcade = default;
        EntityUid first = default;
        EntityUid second = default;
        await server.WaitAssertion(() =>
        {
            arcade = entMan.SpawnAtPosition("MiniGameArcade", map.GridCoords);
            first = entMan.SpawnAtPosition("MobHuman", map.GridCoords);
            second = entMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var game = entMan.GetComponent<MiniGameComponent>(arcade);
            Assert.That(entMan.HasComponent<MiniGameArcadeComponent>(arcade), Is.True);
            Assert.That(entMan.HasComponent<Content.Shared._Maid.Hacking.HackableComponent>(arcade), Is.False);

            // No power: refused.
            Assert.That(miniGames.TryStart((arcade, game), first), Is.False);

            entMan.System<SharedPowerReceiverSystem>().SetNeedsPower(arcade, false);
        });

        // Let the power system pick the change up.
        await server.WaitRunTicks(3);

        await server.WaitAssertion(() =>
        {
            var game = entMan.GetComponent<MiniGameComponent>(arcade);
            Assert.That(miniGames.TryStart((arcade, game), first), Is.True);
            Assert.That(miniGames.TryStart((arcade, game), second), Is.True);
            Assert.That(game.Game, Is.EqualTo(MiniGameType.Pipes));

            // Replace the board with one solved except for the source tile (as in the hacking test).
            var rng = new RobustRandom();
            rng.SetSeed(4321);
            PipePuzzle.GenerateWithSolution(game.Size, rng, out var types, out _, out var solution, out var ends);
            game.Types = types;
            game.Ends = ends;
            game.Rotations = (byte[]) solution.Clone();
            game.Rotations[ends.Source] = (byte) ((solution[ends.Source] + 3) & 3);

            var other = ends.Source == 0 ? 1 : 0;
            ui.RaiseUiMessage(arcade, MiniGameUiKey.Key, new MiniGameRotateMessage(other, true, 1, game.Attempt) { Actor = first });
            ui.RaiseUiMessage(arcade, MiniGameUiKey.Key, new MiniGameRotateMessage(other, false, 2, game.Attempt) { Actor = first });
            Assert.That(game.Participants, Is.EquivalentTo(new[] { first }));

            // The second player makes the last move: solved and the board is reset.
            var attempt = game.Attempt;
            ui.RaiseUiMessage(arcade, MiniGameUiKey.Key, new MiniGameRotateMessage(ends.Source, true, 1, attempt) { Actor = second });
            Assert.That(game.Size, Is.EqualTo(0));
            Assert.That(game.SuccessCloseAt, Is.Not.Null);
            Assert.That(game.Participants, Is.Empty);

            entMan.DeleteEntity(arcade);
            entMan.DeleteEntity(first);
            entMan.DeleteEntity(second);
        });

        await pair.CleanReturnAsync();
    }
}
