using Content.Server._Maid.Hacking;
using Content.Shared._Maid.Hacking;
using Content.Shared.Lock;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class HackingTest
{
    /// <summary>
    /// Timeouts count as failures; reaching RetryCount hack-locks the crate; a forced hack (I.C.E. Breaker path)
    /// still works on a hack-locked crate, unlocks it and resets the counter.
    /// </summary>
    [Test]
    public async Task RetryLimitAndForceHack()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var timing = server.ResolveDependency<IGameTiming>();
        var hacking = entMan.System<HackableSystem>();

        var map = await pair.CreateTestMap();

        EntityUid crate = default;
        EntityUid user = default;
        await server.WaitAssertion(() =>
        {
            crate = entMan.SpawnEntity("CrateHackTestRetryLimited", map.GridCoords);
            user = entMan.SpawnEntity("MobHuman", map.GridCoords);
            var comp = entMan.GetComponent<HackableComponent>(crate);
            Assert.That(comp.RetryCount, Is.EqualTo(3));
            Assert.That(comp.Game, Is.EqualTo(HackGame.Minesweeper));
            Assert.That(entMan.GetComponent<LockComponent>(crate).Locked, Is.True);
        });

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await server.WaitPost(() =>
            {
                // Simulate a running attempt whose time has run out; the server update loop locks it out.
                var comp = entMan.GetComponent<HackableComponent>(crate);
                comp.Size = MinesweeperPuzzle.SizeFor(comp.Difficulty);
                comp.Revealed = new bool[comp.Size * comp.Size];
                comp.Marks = new byte[comp.Size * comp.Size];
                comp.LockedOut = false;
                comp.EndTime = timing.CurTime - TimeSpan.FromSeconds(1);
            });
            await server.WaitRunTicks(2);

            var expected = attempt;
            await server.WaitAssertion(() =>
            {
                var comp = entMan.GetComponent<HackableComponent>(crate);
                Assert.That(comp.LockedOut, Is.True);
                Assert.That(comp.Failures, Is.EqualTo(expected));
                Assert.That(comp.HackLocked, Is.EqualTo(expected >= 3));
            });
        }

        await server.WaitAssertion(() =>
        {
            var comp = entMan.GetComponent<HackableComponent>(crate);
            Assert.That(hacking.ForceHack((crate, comp), user), Is.True);
            Assert.That(comp.Failures, Is.EqualTo(0));
            Assert.That(comp.HackLocked, Is.False);
            Assert.That(comp.Size, Is.EqualTo(0));
            Assert.That(entMan.GetComponent<LockComponent>(crate).Locked, Is.False);

            // Nothing left to hack once the lock is open.
            Assert.That(hacking.ForceHack((crate, comp), user), Is.False);

            entMan.DeleteEntity(crate);
            entMan.DeleteEntity(user);
        });

        await pair.CleanReturnAsync();
    }
}
