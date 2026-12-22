#nullable enable
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Disposal.Components;
using Content.Shared.Throwing;

namespace Content.IntegrationTests.Tests._Maid;

public sealed class DisposalThrowTest : InteractionTest
{
    [Test]
    public async Task ThrownItemQueuesFlush()
    {
        await SpawnTarget("DisposalUnit");

        await Server.WaitAssertion(() =>
        {
            var unit = SEntMan.GetComponent<DisposalUnitComponent>(STarget!.Value);
            Assert.That(unit.NextFlush, Is.Null);

            var item = SEntMan.SpawnEntity("Crowbar", SEntMan.GetCoordinates(PlayerCoords));
            var ev = new ThrowHitByEvent(item, STarget.Value, SEntMan.EnsureComponent<ThrownItemComponent>(item));
            SEntMan.EventBus.RaiseLocalEvent(STarget.Value, ev);

            Assert.That(unit.Container.Contains(item));
            Assert.That(unit.NextFlush, Is.Not.Null);
        });
    }
}
