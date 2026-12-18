using System.Linq;
using System.Numerics;
using Content.Server.Weapons.Ranged.Systems;
using Content.Server.Storage.Components;
using Content.Shared.Interaction;
using Content.Shared.Sound.Components;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.ResourceManagement;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class ArchivedItemSoundTest
{
    private const string RyanSound = "/Audio/_Maid/Override/Legacy/ryan.ogg";
    private const string CprSound = "/Audio/_Maid/Override/Legacy/CPR.ogg";
    private const string CassetteSound = "/Audio/_Maid/Override/White/Jukebox/Tapes/tape_fall.ogg";
    private const string ReloadSound = "/Audio/_Maid/Override/White/Gun/insert.ogg";

    [Test]
    public async Task CassetteLandingAndHristovReloadEmitArchivedRecordings()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        var origin = new EntityCoordinates(map.Grid, new Vector2(0.5f, 0.5f));

        await server.WaitAssertion(() =>
        {
            var console = entities.SpawnAtPosition("ComputerComms", origin);
            var keyboard = entities.GetComponent<EmitSoundOnUIOpenComponent>(console).Sound;
            Assert.That(keyboard, Is.TypeOf<SoundCollectionSpecifier>());
            Assert.That(((SoundCollectionSpecifier) keyboard!).Collection?.Id, Is.EqualTo("Keyboard"));
            Assert.That(keyboard!.Params.Pitch, Is.EqualTo(1f));
            Assert.That(keyboard.Params.Variation, Is.Null);

            var closet = entities.SpawnAtPosition("ClosetCursed", origin);
            var departure = entities.GetComponent<CursedEntityStorageComponent>(closet).CursedSound;
            Assert.That(departure, Is.TypeOf<SoundPathSpecifier>());
            Assert.That(((SoundPathSpecifier) departure).Path.ToString(),
                Is.EqualTo("/Audio/_Maid/Override/Effects/teleport_departure.ogg"));
            Assert.That(departure.Params.Variation, Is.Null);
            Assert.That(departure.Params.Pitch, Is.EqualTo(1f));

            var ryan = entities.SpawnAtPosition("PlushieRyanForg", origin);
            var squeak = entities.GetComponent<EmitSoundOnActivateComponent>(ryan).Sound;
            Assert.That(((SoundPathSpecifier) squeak!).Path.ToString(), Is.EqualTo(RyanSound));
            var cpr = new Content.Server.Medical.CPR.CPRTrainingComponent();
            Assert.That(((SoundPathSpecifier) cpr.CPRSound).Path.ToString(), Is.EqualTo(CprSound));

            var cassette = entities.SpawnAtPosition("MaidBlankCassette", origin);
            var land = new LandEvent(null, PlaySound: true);
            entities.EventBus.RaiseLocalEvent(cassette, ref land);
            Assert.That(entities.EntityQuery<AudioComponent>().Any(audio => audio.FileName == CassetteSound), Is.True);

            var gun = entities.SpawnAtPosition("WeaponSniperHristov", origin);
            var user = entities.SpawnAtPosition("MobHuman", origin);
            var cartridge = entities.SpawnAtPosition("CartridgeAntiMateriel", origin);
            var provider = entities.GetComponent<BallisticAmmoProviderComponent>(gun);
            server.System<GunSystem>().SetBallisticUnspawned((gun, provider), 0);

            var insert = new InteractUsingEvent(user, cartridge, gun, origin);
            entities.EventBus.RaiseLocalEvent(gun, insert);
            Assert.That(insert.Handled, Is.True);
            Assert.That(entities.EntityQuery<AudioComponent>().Any(audio => audio.FileName == ReloadSound), Is.True);
        });

        await pair.Client.WaitAssertion(() =>
        {
            var resources = pair.Client.ResolveDependency<IResourceCache>();
            foreach (var path in new[] { CassetteSound, ReloadSound, RyanSound, CprSound })
                Assert.That(resources.GetResource<AudioResource>(path).AudioStream.Length, Is.GreaterThan(TimeSpan.Zero));
        });

        await pair.CleanReturnAsync();
    }
}
