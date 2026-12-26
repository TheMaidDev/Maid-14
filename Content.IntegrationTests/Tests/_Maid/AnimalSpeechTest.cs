#nullable enable
using System.Linq;
using Content.Server._EinsteinEngines.Language;
using Content.Server._Maid.Language;
using Content.Server.Polymorph.Systems;
using Content.Shared._EinsteinEngines.Language;
using Content.Shared._EinsteinEngines.Language.Components;
using Content.Shared.EntityEffects;
using Content.Shared.EntityEffects.Effects;
using Content.Shared.Mind;
using Content.Shared.Polymorph;
using Content.Shared.Research.Prototypes;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
///     Animal speech: nobody understands animal languages, animals understand the common language
///     and speak it only after cognizine; listed exceptions keep their own rules.
/// </summary>
[TestFixture]
public sealed class AnimalSpeechTest
{
    private const string Common = "TauCetiBasic";
    private const string Mouse = "Mouse";

    private sealed class Ctx(IEntityManager entMan, EntityCoordinates coords)
    {
        public readonly LanguageSystem Language = entMan.System<LanguageSystem>();
        public readonly SharedMindSystem Mind = entMan.System<SharedMindSystem>();

        public EntityUid Spawn(string proto) => entMan.SpawnEntity(proto, coords);

        public bool Understands(EntityUid uid, string language) => Language.CanUnderstand(uid, language);
        public bool Speaks(EntityUid uid, string language) => Language.CanSpeak(uid, language);

        /// <summary>
        ///     Same order as a ghost role takeover: MakeSentient, then the player's mind moves in.
        /// </summary>
        public EntityUid TakeOver(EntityUid uid, string? role = null)
        {
            var mind = Mind.CreateMind(null);
            if (role != null)
            {
                // Roles need a body; the mind gets the role in its previous body, like a changeling before the egg hatches.
                Mind.TransferTo(mind, Spawn("MobHuman"));
                entMan.System<SharedRoleSystem>().MindAddRole(mind, role, silent: true);
            }

            Mind.MakeSentient(uid);
            Mind.TransferTo(mind, uid);
            return mind;
        }
    }

    [Test]
    public async Task AnimalSpeechRules()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.EntMan;
        var protoMan = server.ProtoMan;

        await server.WaitAssertion(() =>
        {
            var c = new Ctx(entMan, map.GridCoords);

            var human = c.Spawn("MobHuman");
            var ghostLike = c.Spawn("MobHuman");
            entMan.EnsureComponent<UniversalLanguageSpeakerComponent>(ghostLike);
            c.Language.UpdateEntityLanguages(ghostLike);

            var mouse = c.Spawn("MobMouse");
            var otherMouse = c.Spawn("MobMouse");
            var hamlet = c.Spawn("MobHamsterHamlet");

            Assert.Multiple(() =>
            {
                // Nobody understands mouse speech: not the crew, not other mice, not itself, not ghosts.
                Assert.That(c.Speaks(mouse, Mouse), Is.True);
                Assert.That(c.Understands(human, Mouse), Is.False);
                Assert.That(c.Understands(otherMouse, Mouse), Is.False);
                Assert.That(c.Understands(mouse, Mouse), Is.False);
                Assert.That(c.Understands(ghostLike, Mouse), Is.False);
                Assert.That(c.Understands(hamlet, Mouse), Is.False);

                // Universal listeners still understand other languages.
                Assert.That(c.Understands(ghostLike, "Draconic"), Is.True);

                // Animals understand the crew, but cannot speak the common language.
                Assert.That(c.Understands(hamlet, Common), Is.True);
                Assert.That(c.Understands(mouse, Common), Is.True);
                Assert.That(c.Speaks(hamlet, Common), Is.False);
            });

            // A player taking over an animal does not get the common language for free.
            c.TakeOver(mouse);
            Assert.That(c.Speaks(mouse, Common), Is.False, "ghost role mouse must not speak common");
            Assert.That(c.Understands(mouse, Common), Is.True);

            // Non-animal ghost roles keep the common language they get today.
            var xeno = c.Spawn("MobXenomorphDrone");
            c.TakeOver(xeno);
            var ghoul = c.Spawn("MobGhoulStalker");
            c.TakeOver(ghoul);
            Assert.Multiple(() =>
            {
                Assert.That(c.Speaks(xeno, Common), Is.True, "xenomorph keeps common");
                Assert.That(c.Speaks(ghoul, Common), Is.True, "ghoul keeps common");
            });

            // Cognizine teaches the common language and switches to it.
            new MakeSentient().Effect(new EntityEffectBaseArgs(mouse, entMan));
            Assert.Multiple(() =>
            {
                Assert.That(c.Speaks(mouse, Common), Is.True, "cognized mouse speaks common");
                Assert.That(entMan.GetComponent<LanguageSpeakerComponent>(mouse).CurrentLanguage, Is.EqualTo(Common));
                // ...but still doesn't understand non-cognized mice.
                Assert.That(c.Understands(mouse, Mouse), Is.False);
            });

            // Rat king and servants: own language, mice don't understand it and they don't understand mice.
            var king = c.Spawn("MobRatKing");
            var servant = c.Spawn("MobRatServant");
            Assert.Multiple(() =>
            {
                Assert.That(c.Speaks(servant, "RatTongue"), Is.True);
                Assert.That(c.Understands(king, "RatTongue"), Is.True);
                Assert.That(c.Understands(servant, "RatTongue"), Is.True);
                Assert.That(c.Understands(otherMouse, "RatTongue"), Is.False);
                Assert.That(c.Understands(king, Mouse), Is.False);
                Assert.That(c.Speaks(king, Common), Is.True);
                Assert.That(c.Understands(servant, Common), Is.True);
            });

            // Dragon and its pack: own language, wild carps are left out.
            var dragon = c.Spawn("MobDragon");
            var packCarp = c.Spawn("MobCarpDragon");
            var packShark = c.Spawn("MobSharkDragon");
            var wildCarp = c.Spawn("MobCarp");
            Assert.Multiple(() =>
            {
                Assert.That(c.Speaks(packCarp, "DragonPack"), Is.True);
                Assert.That(c.Speaks(packShark, "DragonPack"), Is.True);
                Assert.That(c.Understands(dragon, "DragonPack"), Is.True);
                Assert.That(c.Understands(packCarp, "DragonPack"), Is.True);
                Assert.That(c.Understands(wildCarp, "DragonPack"), Is.False);
                Assert.That(c.Understands(dragon, "Carptongue"), Is.False);
                Assert.That(c.Speaks(dragon, Common), Is.True);
                Assert.That(c.Understands(packCarp, Common), Is.True);
            });

            // Big summons and reinforcements speak common, small ones don't.
            Assert.Multiple(() =>
            {
                foreach (var id in new[] { "MobMonkeySyndicateAgent", "MobMonkeySyndicateAgentNukeops", "MobKoboldSyndicateAgent", "MobBatRemilia", "MobCorgiCerberus" })
                {
                    var ent = c.Spawn(id);
                    c.TakeOver(ent);
                    Assert.That(c.Speaks(ent, Common), Is.True, $"{id} speaks common");
                }

                foreach (var id in new[] { "MobCatSyndy", "MobVoidHoundWraith" })
                {
                    var ent = c.Spawn(id);
                    c.TakeOver(ent);
                    Assert.That(c.Speaks(ent, Common), Is.False, $"{id} must not speak common");
                    Assert.That(c.Understands(ent, Common), Is.True, $"{id} understands common");
                }
            });

            // A player polymorphed into an animal speaks only that animal's language.
            var polymorph = entMan.System<PolymorphSystem>();
            var victim = c.Spawn("MobHuman");
            c.TakeOver(victim);
            var polyMouse = polymorph.PolymorphEntity(victim, new PolymorphConfiguration { Entity = "MobMouse", Forced = true });
            Assert.That(polyMouse, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(c.Speaks(polyMouse!.Value, Common), Is.False, "polymorphed mouse must not speak common");
                Assert.That(c.Understands(polyMouse.Value, Common), Is.True);
                Assert.That(c.Speaks(polyMouse.Value, Mouse), Is.True);
            });

            // Changeling: lesser form and egg monkey talk, the headcrab only hisses.
            var ling = c.Spawn("MobHuman");
            c.TakeOver(ling, "MindRoleChangeling");
            var lesser = polymorph.PolymorphEntity(ling, new PolymorphConfiguration { Entity = "MobMonkey", Forced = true });
            Assert.That(lesser, Is.Not.Null);
            Assert.That(c.Speaks(lesser!.Value, Common), Is.True, "changeling lesser form speaks common");

            var ling2 = c.Spawn("MobHuman");
            c.TakeOver(ling2, "MindRoleChangeling");
            var crab = polymorph.PolymorphEntity(ling2, new PolymorphConfiguration { Entity = "MobHeadcrab", Forced = true });
            Assert.That(crab, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(c.Speaks(crab!.Value, Common), Is.False, "changeling headcrab must not speak common");
                Assert.That(c.Understands(crab.Value, Common), Is.True);
                Assert.That(c.Speaks(crab.Value, "Hissing"), Is.True);
            });

            var eggMonkey = c.Spawn("MobMonkey");
            c.TakeOver(eggMonkey, "MindRoleChangeling");
            Assert.That(c.Speaks(eggMonkey, Common), Is.True, "changeling egg monkey speaks common");

            var plainMonkey = c.Spawn("MobMonkey");
            c.TakeOver(plainMonkey);
            Assert.That(c.Speaks(plainMonkey, Common), Is.False, "plain monkey must not speak common");

            // Admin logs show animal speech the way everyone hears it.
            var animalSpeech = entMan.System<AnimalSpeechSystem>();
            var mouseLang = protoMan.Index<LanguagePrototype>(Mouse);
            var commonLang = protoMan.Index<LanguagePrototype>(Common);
            Assert.Multiple(() =>
            {
                Assert.That(animalSpeech.LogText("I hate this station", mouseLang), Is.Not.EqualTo("I hate this station"));
                Assert.That(animalSpeech.LogText("I hate this station", commonLang), Is.EqualTo("I hate this station"));
            });

            // No animal translators to research or print; the librarian implant has no animal languages.
            var tech = protoMan.Index<TechnologyPrototype>("AdvancedTranslation");
            var implant = protoMan.Index<EntityPrototype>("LibrarianTranslatorImplant");
            Assert.That(implant.TryGetComponent<TranslatorImplantComponent>(out var implantComp, entMan.ComponentFactory));
            Assert.Multiple(() =>
            {
                Assert.That(tech.RecipeUnlocks.Select(r => r.Id), Does.Not.Contain("AnimalTranslator"));
                Assert.That(tech.RecipeUnlocks.Select(r => r.Id), Does.Not.Contain("ChevalTranslatorImplanter"));
                Assert.That(implantComp!.SpokenLanguages.Select(l => l.Id), Has.None.AnyOf("Mouse", "Monkey", "Kobold", "Cheval"));
                Assert.That(implantComp.UnderstoodLanguages.Select(l => l.Id), Has.None.AnyOf("Mouse", "Monkey", "Kobold", "Cheval"));
            });
        });

        await pair.CleanReturnAsync();
    }
}
