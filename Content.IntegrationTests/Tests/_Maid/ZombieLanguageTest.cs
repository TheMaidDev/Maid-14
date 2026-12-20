#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.Server.Chat.Systems;
using Content.Server.Zombies;
using Content.Shared._EinsteinEngines.Language;
using Content.Shared._EinsteinEngines.Language.Components;
using Content.Shared._EinsteinEngines.Language.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
///     Zombies only groan, but understand the common language: crew speech is readable for them,
///     and their groans are readable for everyone else.
/// </summary>
[TestFixture]
public sealed class ZombieLanguageTest
{
    private static readonly ProtoId<LanguagePrototype> Common = "TauCetiBasic";
    private static readonly ProtoId<LanguagePrototype> Xeno = "Xeno";

    [Test]
    public async Task ZombieSpeaksAndUnderstandsOnlyCommon()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var zombieSys = entMan.System<ZombieSystem>();
            var language = entMan.System<SharedLanguageSystem>();
            var chat = entMan.System<ChatSystem>();
            var loc = server.ResolveDependency<ILocalizationManager>();

            var zombie = entMan.SpawnEntity("MobHuman", map.GridCoords);
            var human = entMan.SpawnEntity("MobHuman", map.GridCoords);
            zombieSys.ZombifyEntity(zombie);

            var speaker = entMan.GetComponent<LanguageSpeakerComponent>(zombie);
            Assert.Multiple(() =>
            {
                // MakeSentient may append a duplicate entry to the cached lists, so compare distinct values.
                Assert.That(speaker.SpokenLanguages.Distinct(), Is.EquivalentTo(new[] { Common }));
                Assert.That(speaker.UnderstoodLanguages.Distinct(), Is.EquivalentTo(new[] { Common }));
                Assert.That(speaker.CurrentLanguage, Is.EqualTo(Common.Id));

                // Crew speech is readable for the zombie, xenomorph speech is not.
                Assert.That(language.CanUnderstand(zombie, Common), Is.True);
                Assert.That(language.CanUnderstand(zombie, Xeno), Is.False);

                // The crew understands the language the zombie speaks.
                Assert.That(language.CanUnderstand(human, Common), Is.True);
            });

            // Whatever the zombie says comes out as a groan.
            var groans = new HashSet<string>();
            for (var i = 1; i <= 7; i++)
                groans.Add(loc.GetString($"accent-words-zombie-{i}"));

            var commonProto = language.GetLanguagePrototype(Common)!;
            var said = chat.TransformSpeech(zombie, "Hello, I am still human!", commonProto);
            Assert.That(groans, Does.Contain(said));
        });

        await pair.CleanReturnAsync();
    }
}
