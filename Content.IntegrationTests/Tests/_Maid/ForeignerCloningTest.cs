using System.Linq;
using Content.Server._EinsteinEngines.Language;
using Content.Server._EinsteinEngines.Traits.Assorted;
using Content.Server.Cloning;
using Content.Shared._EinsteinEngines.Language.Components.Translators;
using Content.Shared._EinsteinEngines.Language.Systems;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
///     Cloning a foreigner in a cloning pod must not spawn a new translator in the clone's hands,
///     while clones made with belongings (paradox clone) still get one.
/// </summary>
[TestFixture]
public sealed class ForeignerCloningTest
{
    [Test]
    public async Task ClonePodGivesNoTranslator()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var cloning = entMan.System<CloningSystem>();
        var hands = entMan.System<SharedHandsSystem>();
        var xforms = entMan.System<SharedTransformSystem>();

        var map = await pair.CreateTestMap();

        int HeldTranslators(EntityUid uid)
        {
            return hands.EnumerateHeld(uid).Count(item => entMan.HasComponent<HandheldTranslatorComponent>(item));
        }

        await server.WaitAssertion(() =>
        {
            var original = entMan.SpawnEntity("MobHuman", map.GridCoords);
            entMan.AddComponent(original, new ForeignerTraitComponent { BaseTranslator = "TranslatorForeigner" });
            Assert.That(HeldTranslators(original), Is.EqualTo(1), "The foreigner did not get a translator on spawn");

            var coords = xforms.GetMapCoordinates(original);

            Assert.That(cloning.TryCloning(original, coords, "CloningPod", out var podClone), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(HeldTranslators(podClone!.Value), Is.Zero, "The pod clone got a translator");
                Assert.That(entMan.HasComponent<ForeignerTraitComponent>(podClone.Value), Is.False);
                Assert.That(entMan.GetComponent<LanguageKnowledgeComponent>(podClone.Value).SpokenLanguages,
                    Does.Not.Contain(SharedLanguageSystem.FallbackLanguagePrototype),
                    "The pod clone should still be a foreigner");
            });

            Assert.That(cloning.TryCloning(original, coords, "Antag", out var paradoxClone), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(entMan.HasComponent<ForeignerTraitComponent>(paradoxClone!.Value), Is.True);
                Assert.That(HeldTranslators(paradoxClone.Value), Is.EqualTo(1), "The paradox clone got no translator");
            });

            entMan.DeleteEntity(original);
            entMan.DeleteEntity(podClone);
            entMan.DeleteEntity(paradoxClone);
        });

        await pair.CleanReturnAsync();
    }
}
