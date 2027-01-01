#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.Server.Lathe;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Lathe;

namespace Content.IntegrationTests.Tests._Maid;

public sealed class EmaggedLatheTest : InteractionTest
{
    /// <summary>
    /// The full emagged stock, research included, is the WD one.
    /// </summary>
    [Test]
    [TestCase("Autolathe", 63, "CartridgePistol", "Stunbaton")]
    [TestCase("Autolathe", 63, "MagazineBoxPistolHighVelocity", "Stunbaton")]
    [TestCase("AutolatheHyperConvection", 63, "CartridgePistol", "Stunbaton")]
    [TestCase("Protolathe", 22, "ClothingHandsGlovesMagnetic", "WeaponEnergyRifle")]
    [TestCase("ProtolatheHyperConvection", 22, "ClothingHandsGlovesMagnetic", "WeaponEnergyRifle")]
    [TestCase("SecurityTechFab", 8, "CartridgeAntiMateriel", "MagazineHighCaliber")]
    [TestCase("AmmoTechFab", 6, "CartridgeAntiMateriel", "MagazineHighCaliber")]
    public async Task EmagStock(string lathe, int count, string has, string hasNot)
    {
        await SpawnTarget(lathe);

        await Server.WaitAssertion(() =>
        {
            var emag = SEntMan.GetComponent<EmagLatheRecipesComponent>(STarget!.Value);
            var recipes = emag.EmagStaticPacks.Concat(emag.EmagDynamicPacks)
                .SelectMany(pack => ProtoMan.Index(pack).Recipes)
                .Select(recipe => recipe.Id)
                .ToHashSet();

            Assert.That(recipes, Has.Count.EqualTo(count));
            Assert.That(recipes, Does.Contain(has));
            Assert.That(recipes, Does.Not.Contain(hasNot));
        });
    }

    [Test]
    public async Task SingleRoundsNeedAnEmag()
    {
        await SpawnTarget("Autolathe");
        Assert.That(Available(), Does.Not.Contain("CartridgePistol"));

        await InteractUsing("Emag");
        Assert.That(Available(), Does.Contain("CartridgePistol"));
    }

    private List<string> Available()
    {
        var uid = STarget!.Value;
        return SEntMan.System<LatheSystem>()
            .GetAvailableRecipes(uid, SEntMan.GetComponent<LatheComponent>(uid))
            .Select(recipe => recipe.Id)
            .ToList();
    }
}
