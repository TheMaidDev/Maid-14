using Content.Server._Maid.Hacking;
using Content.Server._Maid.MiniGames;
using Content.Shared._Maid.Hacking;
using Content.Shared._Maid.MiniGames;
using Content.Shared.Access.Components;
using Content.Shared.Lock;
using Content.Shared.Storage.EntitySystems;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class HackingTest
{
    /// <summary>
    /// Unlocking mid-attempt resets it; timeouts count as failures; reaching RetryCount hack-locks the crate; a forced hack (I.C.E. Breaker path)
    /// still works on a hack-locked crate, unlocks it and resets the counter, shows the success state to the open window
    /// and closes it after the display time.
    /// </summary>
    [Test]
    public async Task RetryLimitAndForceHack()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var timing = server.ResolveDependency<IGameTiming>();
        var hacking = entMan.System<HackableSystem>();
        var lockSys = entMan.System<LockSystem>();
        var ui = entMan.System<UserInterfaceSystem>();

        var map = await pair.CreateTestMap();

        EntityUid crate = default;
        EntityUid user = default;
        await server.WaitAssertion(() =>
        {
            crate = entMan.SpawnAtPosition("CrateHackTestRetryLimited", map.GridCoords);
            user = entMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var comp = entMan.GetComponent<MiniGameComponent>(crate);
            Assert.That(comp.RetryCount, Is.EqualTo(3));
            Assert.That(comp.Game, Is.EqualTo(MiniGameType.Minesweeper));
            Assert.That(entMan.GetComponent<LockComponent>(crate).Locked, Is.True);
        });

        // Unlocking by other means mid-attempt closes the window and resets the board, keeping the counter.
        await server.WaitAssertion(() =>
        {
            var ent = (crate, entMan.GetComponent<HackableComponent>(crate));
            var game = entMan.GetComponent<MiniGameComponent>(crate);
            Assert.That(hacking.TryStartHack(ent, user), Is.True);
            Assert.That(game.Size, Is.GreaterThan(0));
            Assert.That(entMan.HasComponent<ActiveMiniGameComponent>(crate), Is.True);
            Assert.That(ui.IsUiOpen(crate, MiniGameUiKey.Key, user), Is.True);

            game.Failures = 1;
            lockSys.Unlock(crate, null);
            Assert.That(ui.IsUiOpen(crate, MiniGameUiKey.Key, user), Is.False);
            Assert.That(game.Size, Is.EqualTo(0));
            Assert.That(entMan.HasComponent<ActiveMiniGameComponent>(crate), Is.False);
            // The counter survives the unlock; only a win resets it.
            Assert.That(game.Failures, Is.EqualTo(1));
            game.Failures = 0;

            // Nothing to hack while unlocked.
            Assert.That(hacking.TryStartHack(ent, user), Is.False);
            lockSys.Lock(crate, null);
        });

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await server.WaitPost(() =>
            {
                // Start a real attempt, then make it run out of time; the server update loop locks it out.
                var comp = entMan.GetComponent<MiniGameComponent>(crate);
                Assert.That(hacking.TryStartHack((crate, entMan.GetComponent<HackableComponent>(crate)), user), Is.True);
                Assert.That(comp.LockedOut, Is.False);
                comp.EndTime = timing.CurTime - TimeSpan.FromSeconds(1);
            });
            await server.WaitRunTicks(3);

            var expected = attempt;
            await server.WaitAssertion(() =>
            {
                var comp = entMan.GetComponent<MiniGameComponent>(crate);
                // Counted once, however many ticks passed since expiry.
                Assert.That(comp.LockedOut, Is.True);
                Assert.That(comp.Failures, Is.EqualTo(expected));
                Assert.That(comp.RetriesExhausted, Is.EqualTo(expected >= 3));
                Assert.That(entMan.HasComponent<ActiveMiniGameComponent>(crate), Is.False);
            });
        }

        await server.WaitAssertion(() =>
        {
            // Hack-locked: no new attempt can start.
            var comp = entMan.GetComponent<MiniGameComponent>(crate);
            Assert.That(hacking.TryStartHack((crate, entMan.GetComponent<HackableComponent>(crate)), user), Is.False);
            Assert.That(comp.LockedOut, Is.True);
        });

        await server.WaitAssertion(() =>
        {
            var comp = entMan.GetComponent<MiniGameComponent>(crate);
            Assert.That(hacking.ForceHack((crate, entMan.GetComponent<HackableComponent>(crate)), user), Is.True);
            Assert.That(comp.Failures, Is.EqualTo(0));
            Assert.That(comp.RetriesExhausted, Is.False);
            Assert.That(comp.Size, Is.EqualTo(0));
            Assert.That(entMan.GetComponent<LockComponent>(crate).Locked, Is.False);
            // Access switched to open access: the crate no longer has requirements.
            Assert.That(entMan.GetComponent<AccessReaderComponent>(crate).AccessLists, Is.Empty);

            // The open window stays open with the success overlay (the unlock must not close it), and no new attempt
            // can start meanwhile.
            Assert.That(ui.IsUiOpen(crate, MiniGameUiKey.Key, user), Is.True);
            Assert.That(ui.TryGetUiState<MiniGameBuiState>(crate, MiniGameUiKey.Key, out var state), Is.True);
            Assert.That(state!.Solved, Is.True);
            Assert.That(comp.SuccessCloseAt, Is.Not.Null);
            Assert.That(entMan.HasComponent<ActiveMiniGameComponent>(crate), Is.True);
            Assert.That(hacking.TryStartHack((crate, entMan.GetComponent<HackableComponent>(crate)), user), Is.False);

            // Nothing left to hack once the lock is open.
            Assert.That(hacking.ForceHack((crate, entMan.GetComponent<HackableComponent>(crate)), user), Is.False);

            // Skip the display time; the server then closes the window itself.
            comp.SuccessCloseAt = timing.CurTime - TimeSpan.FromSeconds(0.1);
        });
        await server.WaitRunTicks(3);

        await server.WaitAssertion(() =>
        {
            var comp = entMan.GetComponent<MiniGameComponent>(crate);
            Assert.That(ui.IsUiOpen(crate, MiniGameUiKey.Key, user), Is.False);
            Assert.That(comp.SuccessCloseAt, Is.Null);
            Assert.That(comp.Size, Is.EqualTo(0));
            Assert.That(entMan.HasComponent<ActiveMiniGameComponent>(crate), Is.False);

            entMan.DeleteEntity(crate);
            entMan.DeleteEntity(user);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Pipe moves through the real BUI message path: stale-attempt moves are ignored, accepted moves are acknowledged
    /// per player for client prediction, and the solving move keeps the window open with a solved state while the
    /// effect (unlock) is applied at once.
    /// </summary>
    [Test]
    public async Task PipeMovesAndSuccessOverlay()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var hacking = entMan.System<HackableSystem>();
        var ui = entMan.System<UserInterfaceSystem>();

        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var crate = entMan.SpawnAtPosition("CrateHackTestPipesEasy", map.GridCoords);
            var user = entMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var comp = entMan.GetComponent<MiniGameComponent>(crate);
            Assert.That(hacking.TryStartHack((crate, entMan.GetComponent<HackableComponent>(crate)), user), Is.True);
            Assert.That(comp.Size, Is.EqualTo(PipePuzzle.SizeFor(MiniGameDifficulty.Easy)));
            Assert.That(comp.Ends.IsValid(comp.Size), Is.True);

            // Replace the board with one whose solution is known: solved except for the source tile.
            var rng = new RobustRandom();
            rng.SetSeed(1234);
            PipePuzzle.GenerateWithSolution(comp.Size, rng, out var types, out _, out var solution, out var ends);
            comp.Types = types;
            comp.Ends = ends;
            comp.Rotations = (byte[]) solution.Clone();
            comp.Rotations[ends.Source] = (byte) ((solution[ends.Source] + 3) & 3);
            Assert.That(PipePuzzle.IsSolved(comp.Size, comp.Types, comp.Rotations, ends), Is.False);

            void Send(int index, bool cw, int seq, int attempt)
            {
                var msg = new MiniGameRotateMessage(index, cw, seq, attempt) { Actor = user };
                ui.RaiseUiMessage(crate, MiniGameUiKey.Key, msg);
            }

            // A move made on another board is ignored.
            var before = comp.Rotations[ends.Source];
            Send(ends.Source, true, 1, comp.Attempt - 1);
            Assert.That(comp.Rotations[ends.Source], Is.EqualTo(before));
            Assert.That(comp.RotateAcks.ContainsKey(user), Is.False);

            // An accepted move is applied and acknowledged in the pushed state.
            var other = ends.Source == 0 ? 1 : 0;
            var otherRot = comp.Rotations[other];
            Send(other, true, 5, comp.Attempt);
            Assert.That(comp.Rotations[other], Is.EqualTo((byte) ((otherRot + 1) & 3)));
            Assert.That(comp.RotateAcks[user], Is.EqualTo(5));
            Assert.That(ui.TryGetUiState<MiniGameBuiState>(crate, MiniGameUiKey.Key, out var state), Is.True);
            Assert.That(state!.RotateAcks[entMan.GetNetEntity(user)], Is.EqualTo(5));
            Assert.That(state.Ends, Is.EqualTo(ends));
            Assert.That(state.Style, Is.EqualTo(MiniGameStyle.Nanotrasen));
            Send(other, false, 6, comp.Attempt);
            Assert.That(comp.Rotations[other], Is.EqualTo(otherRot));

            // The solving move: effect applied now, window kept open with the solved state, board reset.
            Send(ends.Source, true, 7, comp.Attempt);
            Assert.That(entMan.GetComponent<LockComponent>(crate).Locked, Is.False);
            Assert.That(ui.IsUiOpen(crate, MiniGameUiKey.Key, user), Is.True);
            Assert.That(ui.TryGetUiState(crate, MiniGameUiKey.Key, out state), Is.True);
            Assert.That(state!.Solved, Is.True);
            Assert.That(state.Size, Is.EqualTo(PipePuzzle.SizeFor(MiniGameDifficulty.Easy)));
            Assert.That(comp.Size, Is.EqualTo(0));
            Assert.That(comp.SuccessCloseAt, Is.Not.Null);

            entMan.DeleteEntity(crate);
            entMan.DeleteEntity(user);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>Reveals cells through the real BUI message path until a mine is hit (first reveal places the mines).</summary>
    private static void HitMine(IEntityManager entMan, UserInterfaceSystem ui, EntityUid crate, EntityUid user)
    {
        var comp = entMan.GetComponent<MiniGameComponent>(crate);
        ui.RaiseUiMessage(crate, MiniGameUiKey.Key, new MiniGameMinesweeperActionMessage(0, 0, MinesweeperPuzzle.ActionReveal) { Actor = user });
        Assert.That(comp.Mines, Is.Not.Null);
        var mine = Array.IndexOf(comp.Mines!, true);
        ui.RaiseUiMessage(crate, MiniGameUiKey.Key,
            new MiniGameMinesweeperActionMessage(mine % comp.Size, mine / comp.Size, MinesweeperPuzzle.ActionReveal) { Actor = user });
        Assert.That(comp.HitIndex, Is.EqualTo(mine));
    }

    /// <summary>
    /// A mine hit locks out at once but keeps the lost board for the loss animation: a viewer joining meanwhile gets
    /// the same lost board; afterwards opening starts a new attempt.
    /// </summary>
    [Test]
    public async Task MinesweeperLossKeepsBoardDuringAnimation()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var timing = server.ResolveDependency<IGameTiming>();
        var hacking = entMan.System<HackableSystem>();
        var ui = entMan.System<UserInterfaceSystem>();

        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var crate = entMan.SpawnAtPosition("CrateHackTestMinesweeperEasy", map.GridCoords);
            var user = entMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var other = entMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var comp = entMan.GetComponent<MiniGameComponent>(crate);
            Assert.That(hacking.TryStartHack((crate, entMan.GetComponent<HackableComponent>(crate)), user), Is.True);
            var attempt = comp.Attempt;

            HitMine(entMan, ui, crate, user);
            Assert.That(comp.LockedOut, Is.True);
            Assert.That(comp.LossEndAt, Is.EqualTo(timing.CurTime + MiniGameBuiState.LossDisplayTime));
            Assert.That(ui.TryGetUiState<MiniGameBuiState>(crate, MiniGameUiKey.Key, out var state), Is.True);
            Assert.That(state!.Lost, Is.True);
            Assert.That(state.LossStart, Is.EqualTo(timing.CurTime));

            // Joining during the animation: same lost board, no new attempt.
            Assert.That(hacking.TryStartHack((crate, entMan.GetComponent<HackableComponent>(crate)), other), Is.True);
            Assert.That(comp.Attempt, Is.EqualTo(attempt));
            Assert.That(comp.LockedOut, Is.True);
            Assert.That(ui.IsUiOpen(crate, MiniGameUiKey.Key, other), Is.True);

            // After it: a fresh attempt.
            comp.LossEndAt = timing.CurTime - TimeSpan.FromSeconds(0.1);
            Assert.That(hacking.TryStartHack((crate, entMan.GetComponent<HackableComponent>(crate)), other), Is.True);
            Assert.That(comp.Attempt, Is.EqualTo(attempt + 1));
            Assert.That(comp.LockedOut, Is.False);
            Assert.That(comp.LossEndAt, Is.Null);

            entMan.DeleteEntity(crate);
            entMan.DeleteEntity(user);
            entMan.DeleteEntity(other);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Explosive crate: a mine hit counts the failure at once, refuses further hacking, and after the loss animation
    /// time the crate is destroyed together with its contents.
    /// </summary>
    [Test]
    public async Task ExplosiveCrateDestroysContentsOnLoss()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var timing = server.ResolveDependency<IGameTiming>();
        var hacking = entMan.System<HackableSystem>();
        var ui = entMan.System<UserInterfaceSystem>();
        var storage = entMan.System<SharedEntityStorageSystem>();

        var map = await pair.CreateTestMap();

        EntityUid crate = default;
        EntityUid user = default;
        EntityUid item = default;
        await server.WaitAssertion(() =>
        {
            crate = entMan.SpawnAtPosition("CrateHackTestMinesweeperExplosive", map.GridCoords);
            user = entMan.SpawnAtPosition("MobHuman", map.GridCoords);
            item = entMan.SpawnAtPosition("Crowbar", map.GridCoords);
            Assert.That(storage.Insert(item, crate), Is.True);

            var comp = entMan.GetComponent<MiniGameComponent>(crate);
            var boom = entMan.GetComponent<HackFailureExplosionComponent>(crate);
            Assert.That(hacking.TryStartHack((crate, entMan.GetComponent<HackableComponent>(crate)), user), Is.True);
            Assert.That(comp.Style, Is.EqualTo(MiniGameStyle.Syndicate));
            Assert.That(ui.TryGetUiState<MiniGameBuiState>(crate, MiniGameUiKey.Key, out var styleState), Is.True);
            Assert.That(styleState!.Style, Is.EqualTo(MiniGameStyle.Syndicate));
            HitMine(entMan, ui, crate, user);

            Assert.That(comp.Failures, Is.EqualTo(1));
            Assert.That(comp.RetriesExhausted, Is.True);
            Assert.That(boom.ExplodeAt, Is.EqualTo(timing.CurTime + MiniGameBuiState.LossDisplayTime));
            Assert.That(hacking.CanHack(crate), Is.False);
            Assert.That(hacking.ForceHack((crate, entMan.GetComponent<HackableComponent>(crate)), user), Is.False);

            // Skip the animation time.
            boom.ExplodeAt = timing.CurTime - TimeSpan.FromSeconds(0.1);
        });

        await server.WaitRunTicks(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Deleted(crate), Is.True);
            Assert.That(entMan.Deleted(item), Is.True);
            // The player standing next to the crate survives the removal of the crate itself.
            Assert.That(entMan.Deleted(user), Is.False);
            entMan.DeleteEntity(user);
        });

        await pair.CleanReturnAsync();
    }
}
