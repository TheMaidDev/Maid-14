#nullable enable
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Damage;
using Content.Shared.Emag.Systems;
using Content.Shared.Mobs.Systems;

namespace Content.IntegrationTests.Tests._Maid;

public sealed class EmaggedDefibrillatorTest : InteractionTest
{
    [Test]
    public async Task ShocksTheLivingOnlyWhenEmagged()
    {
        await SpawnTarget("MobHuman");
        var defib = await PlaceInHands("Defibrillator");

        await Interact();
        Assert.That(GetShock(), Is.Zero, "A regular defibrillator must not harm the living");

        await Server.WaitAssertion(() =>
        {
            var emag = SEntMan.SpawnEntity("EmagUnlimited", SEntMan.GetCoordinates(PlayerCoords));
            Assert.That(SEntMan.System<EmagSystem>().TryEmagEffect(emag, SPlayer, ToServer(defib)));
        });

        await Interact();
        Assert.That(GetShock(), Is.InRange(18f, 22f));
        Assert.That(SEntMan.System<MobStateSystem>().IsAlive(STarget!.Value));
    }

    private float GetShock()
    {
        var damage = SEntMan.GetComponent<DamageableComponent>(STarget!.Value).Damage.DamageDict;
        return damage.TryGetValue("Shock", out var shock) ? shock.Float() : 0f;
    }
}
