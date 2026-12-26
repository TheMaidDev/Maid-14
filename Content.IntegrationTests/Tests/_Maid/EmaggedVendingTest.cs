#nullable enable
using Content.Shared.VendingMachines;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class EmaggedVendingTest
{
    /// <summary>
    /// Emagged stock taken from WD, and Maid-only items that must stay out of it.
    /// </summary>
    [Test]
    public async Task EmaggedStock()
    {
        await using var pair = await PoolManager.GetServerClient();
        var proto = pair.Server.ResolveDependency<IPrototypeManager>();

        Assert.Multiple(() =>
        {
            Check("AtmosDrobeInventory", ("ClothingOuterSuitAtmosFire", 0), ("ClothingHeadHelmetAtmosFire", 0));
            Check("PietyVendInventory", ("ClothingNeckScarfStripedBlack", 3));
            Check("ChefvendInventory", ("WeaponCroissant", 0), ("WeaponBaguette", 0));
            Check("ChemVendInventory", ("ChemistryBottleToxin", 1), ("VestineChemistryVial", 0));
            Check("CigaretteMachineInventory", ("CigPackSyndicate", 2), ("CybersunFlippo", 0));
            Check("HotDrinksMachineInventory", ("DrinkNothing", 2));
            Check("RobustSoftdrinksInventory", ("DrinkChangelingStingCan", 2));
            Check("SodaInventory", ("DrinkChangelingStingCan", 3));
            Check("SpaceUpInventory", ("DrinkChangelingStingCan", 2));
            Check("StarkistInventory", ("DrinkChangelingStingCan", 2));
            Check("DetDrobeInventory", ("CameraBug", 0));
            Check("DinnerwareInventory", ("ThrowingKnife", 0));
            Check("GoodCleanFunInventory", ("BalloonSyn", 3), ("CardBoxSyndicate", 0));
            Check("HappyHonkDispenserInventory", ("HappyHonkCluwne", 3), ("HappyHonkNukie", 3));
            Check("JaniDrobeInventory", ("ClothingUniformJumpskirtJanimaidmini", 2), ("SlipocalypseClusterSoap", 0));
            Check("NanoMedPlusInventory", ("StimpackMini", 1), ("SyringeMicroplastics", 0));
            Check("SecTechInventory", ("ExGrenade", 1), ("Truncheon", 1), ("SarinGasGrenade", 0), ("WeaponFlareGunSecurity", 0));
            Check("MegaSeedServitorInventory", ("FlyAmanitaSeeds", 1), ("RealCapfruitSeeds", 0));
            Check("SustenanceInventory", ("KitchenKnife", 2), ("SpaceMedipen", 3));
            Check("SyndieDrobeInventory", ("ClothingUniformJumpskirtTacticalMaid", 5), ("ClothingHeadHatTacticalMaidHeadband", 5), ("ClothingHandsTacticalMaidGloves", 5));
            Check("AutoDrobeInventory", ("ClothingOuterPonchoClassicRobust", 0), ("ClothingHeadHatCowboyBrownRobust", 0));
            Check("WinterDrobeInventory", ("ClothingNeckScarfStripedSyndieGreen", 3), ("ClothingNeckScarfStripedSyndieRed", 3), ("ClothingNeckScarfStripedCentcom", 3));
            Check("YouToolInventory", ("ClothingHandsGlovesExplosiveShock", 0));
            Check("PTechInventory", ("AgentIDCard", 1));
            Assert.That(proto.Index<VendingMachineInventoryPrototype>("AtmosDrobeInventory").StartingInventory,
                Does.ContainKey(new EntProtoId("ClothingOuterSuitAtmosFire")));
        });

        await pair.CleanReturnAsync();
        return;

        void Check(string id, params (string Item, uint Amount)[] items)
        {
            var stock = proto.Index<VendingMachineInventoryPrototype>(id).EmaggedInventory;
            foreach (var (item, amount) in items)
            {
                uint actual = 0;
                stock?.TryGetValue(item, out actual);
                Assert.That(actual, Is.EqualTo(amount), $"{id}: {item}");
            }
        }
    }
}
