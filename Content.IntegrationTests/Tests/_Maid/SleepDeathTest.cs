#nullable enable
using System.Linq;
using Content.Shared.Actions;
using Content.Shared.Bed.Sleep;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Stunnable;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
[TestOf(typeof(SleepingSystem))]
public sealed class SleepDeathTest
{
    /// <summary>
    /// Somebody who died in their sleep and got revived must see, act and have no leftover wake up button.
    /// </summary>
    [Test]
    public async Task ReviveAfterDyingAsleep()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.EntMan;
        var sleeping = entMan.System<SleepingSystem>();
        var mobState = entMan.System<MobStateSystem>();
        var actions = entMan.System<SharedActionsSystem>();

        EntityUid human = default;

        int WakeButtons() => actions.GetActions(human)
            .Count(a => entMan.GetComponent<MetaDataComponent>(a).EntityPrototype?.ID == SleepingSystem.WakeActionId);

        await server.WaitAssertion(() =>
        {
            human = entMan.SpawnEntity("MobHuman", map.GridCoords);
            Assert.That(sleeping.TrySleeping(human));
            Assert.Multiple(() =>
            {
                Assert.That(entMan.GetComponent<BlindableComponent>(human).IsBlind);
                Assert.That(WakeButtons(), Is.EqualTo(1));
            });
        });

        await server.WaitPost(() => mobState.ChangeMobState(human, MobState.Dead));
        await pair.RunTicksSync(5);
        await server.WaitPost(() => mobState.ChangeMobState(human, MobState.Alive));
        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(entMan.HasComponent<SleepingComponent>(human), Is.False);
                Assert.That(entMan.GetComponent<BlindableComponent>(human).IsBlind, Is.False, "Still blind");
                Assert.That(entMan.HasComponent<StunnedComponent>(human), Is.False, "Still stunned");
                Assert.That(WakeButtons(), Is.Zero, "The wake up button is still there");
            });
        });

        await pair.CleanReturnAsync();
    }
}
