#nullable enable
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.CombatMode;
using Content.Shared.Hands.EntitySystems;

namespace Content.IntegrationTests.Tests._Maid;

public sealed class DisarmTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    [TestCase(0f, true)]
    [TestCase(1f, false)]
    public async Task ShoveKnocksItemOut(float chance, bool keeps)
    {
        await SpawnTarget("MobHuman");
        await PlaceInHands("Crowbar");

        await Server.WaitAssertion(() =>
        {
            var ev = new DisarmedEvent(SPlayer, STarget!.Value, chance);
            SEntMan.EventBus.RaiseLocalEvent(SPlayer, ref ev);

            var held = SEntMan.System<SharedHandsSystem>().GetActiveItem(SPlayer);
            Assert.That(held != null, Is.EqualTo(keeps));
        });
    }

    [Test]
    public async Task BaseChance()
    {
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<CombatModeComponent>(SPlayer).BaseDisarmFailChance, Is.EqualTo(0.6f));
        });
    }
}
