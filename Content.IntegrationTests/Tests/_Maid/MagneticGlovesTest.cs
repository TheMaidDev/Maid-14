#nullable enable
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared._Maid.MagneticGloves;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Standing;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

public sealed class MagneticGlovesTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    [TestCase("ClothingHandsGlovesMagnetic", false)]
    [TestCase("ClothingHandsGlovesMagneticAdvanced", true)]
    public async Task KeepItemsInHands(string proto, bool preventsTheft)
    {
        await PlaceInHands("Crowbar");

        await Server.WaitAssertion(() =>
        {
            var hands = SEntMan.System<SharedHandsSystem>();
            var inventory = SEntMan.System<InventorySystem>();
            var system = SEntMan.System<SharedMagneticGlovesSystem>();
            var gloves = SEntMan.SpawnEntity(proto, SEntMan.GetCoordinates(PlayerCoords));

            Assert.That(inventory.TryEquip(SPlayer, gloves, "gloves", force: true));
            Toggle(gloves);
            Assert.That(system.PreventsTheft(SPlayer), Is.EqualTo(preventsTheft));

            Fall();
            Assert.That(hands.GetActiveItem(SPlayer), Is.Not.Null, "Switched on gloves must hold the item");

            Toggle(gloves);
            Fall();
            Assert.That(hands.GetActiveItem(SPlayer), Is.Null, "Switched off gloves must not hold the item");
        });
    }

    private void Toggle(EntityUid gloves)
    {
        SEntMan.EventBus.RaiseLocalEvent(gloves, new ToggleMagneticGlovesEvent { Performer = SPlayer });
    }

    private void Fall()
    {
        var ev = new DropHandItemsEvent();
        SEntMan.EventBus.RaiseLocalEvent(SPlayer, ref ev);
    }
}
