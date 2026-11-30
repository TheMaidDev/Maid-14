using Content.Server._Maid.Hacking;
using Content.Shared._Maid.Hacking;
using Content.Shared.Lock;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class HackingTest
{
    /// <summary>
    /// Unlocking mid-attempt resets it; timeouts count as failures; reaching RetryCount hack-locks the crate; a forced hack (I.C.E. Breaker path)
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
        var lockSys = entMan.System<LockSystem>();
        var ui = entMan.System<UserInterfaceSystem>();

        var map = await pair.CreateTestMap();

        EntityUid crate = default;
        EntityUid user = default;
        await server.WaitAssertion(() =>
        {
            crate = entMan.SpawnAtPosition("CrateHackTestRetryLimited", map.GridCoords);
            user = entMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var comp = entMan.GetComponent<HackableComponent>(crate);
            Assert.That(comp.RetryCount, Is.EqualTo(3));
            Assert.That(comp.Game, Is.EqualTo(HackGame.Minesweeper));
            Assert.That(entMan.GetComponent<LockComponent>(crate).Locked, Is.True);
        });

        // Unlocking by other means mid-attempt closes the window and resets the board, keeping the counter.
        await server.WaitAssertion(() =>
        {
            var ent = (crate, entMan.GetComponent<HackableComponent>(crate));
            Assert.That(hacking.TryStartHack(ent, user), Is.True);
            Assert.That(ent.Item2.Size, Is.GreaterThan(0));
            Assert.That(entMan.HasComponent<ActiveHackComponent>(crate), Is.True);
            Assert.That(ui.IsUiOpen(crate, HackUiKey.Key, user), Is.True);

            lockSys.Unlock(crate, null);
            Assert.That(ui.IsUiOpen(crate, HackUiKey.Key, user), Is.False);
            Assert.That(ent.Item2.Size, Is.EqualTo(0));
            Assert.That(entMan.HasComponent<ActiveHackComponent>(crate), Is.False);
            Assert.That(ent.Item2.Failures, Is.EqualTo(0));

            // Nothing to hack while unlocked.
            Assert.That(hacking.TryStartHack(ent, user), Is.False);
            lockSys.Lock(crate, null);
        });

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await server.WaitPost(() =>
            {
                // Start a real attempt, then make it run out of time; the server update loop locks it out.
                var comp = entMan.GetComponent<HackableComponent>(crate);
                Assert.That(hacking.TryStartHack((crate, comp), user), Is.True);
                Assert.That(comp.LockedOut, Is.False);
                comp.EndTime = timing.CurTime - TimeSpan.FromSeconds(1);
            });
            await server.WaitRunTicks(3);

            var expected = attempt;
            await server.WaitAssertion(() =>
            {
                var comp = entMan.GetComponent<HackableComponent>(crate);
                // Counted once, however many ticks passed since expiry.
                Assert.That(comp.LockedOut, Is.True);
                Assert.That(comp.Failures, Is.EqualTo(expected));
                Assert.That(comp.HackLocked, Is.EqualTo(expected >= 3));
                Assert.That(entMan.HasComponent<ActiveHackComponent>(crate), Is.False);
            });
        }

        await server.WaitAssertion(() =>
        {
            // Hack-locked: no new attempt can start.
            var comp = entMan.GetComponent<HackableComponent>(crate);
            Assert.That(hacking.TryStartHack((crate, comp), user), Is.False);
            Assert.That(comp.LockedOut, Is.True);
        });

        await server.WaitAssertion(() =>
        {
            var comp = entMan.GetComponent<HackableComponent>(crate);
            Assert.That(hacking.ForceHack((crate, comp), user), Is.True);
            Assert.That(comp.Failures, Is.EqualTo(0));
            Assert.That(comp.HackLocked, Is.False);
            Assert.That(comp.Size, Is.EqualTo(0));
            Assert.That(entMan.GetComponent<LockComponent>(crate).Locked, Is.False);
            Assert.That(ui.IsUiOpen(crate, HackUiKey.Key, user), Is.False);

            // Nothing left to hack once the lock is open.
            Assert.That(hacking.ForceHack((crate, comp), user), Is.False);

            entMan.DeleteEntity(crate);
            entMan.DeleteEntity(user);
        });

        await pair.CleanReturnAsync();
    }
}
