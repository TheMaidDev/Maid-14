using System.IO;
using System.Linq;
using System.Reflection;
using Content.Client._Maid.TTS;
using Content.Shared._Maid.TTS;
using Robust.Shared.Audio.Components;
using Robust.Shared.ContentPack;
using Robust.Shared.GameObjects;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
[TestOf(typeof(TTSSystem))]
// ReSharper disable once InconsistentNaming
public sealed class TTSTest
{
    /// <summary>
    /// Any short ogg file from the game will do, voices are sent in the same format.
    /// </summary>
    private const string VoicePath = "/Audio/Ambience/ambitech3.ogg";

    /// <summary>
    /// Every connection registers a new numbered folder for voice lines, and the engine never forgets the old ones.
    /// The engine compares folder names by their beginning, so a voice line in "/TTS10" is looked up in "/TTS1" too:
    /// a folder left over from an earlier connection must not break the playback.
    /// </summary>
    [Test]
    public async Task VoicePlaysAfterReconnects()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var sRes = pair.Server.ResolveDependency<IResourceManager>();

        byte[] voiceBytes = [];
        await pair.Server.WaitPost(() =>
        {
            using var file = sRes.ContentFileRead(new ResPath(VoicePath));
            using var memory = new MemoryStream();
            file.CopyTo(memory);
            voiceBytes = memory.ToArray();
        });

        var prefix = typeof(TTSSystem).GetField("_prefix", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var nextNumber = typeof(TTSSystem).GetField("_shareIdx", BindingFlags.NonPublic | BindingFlags.Static)!;
        var playVoice = typeof(TTSSystem).GetMethod("OnPlayTTS", BindingFlags.NonPublic | BindingFlags.Instance)!;

        // The client was connected before this, so its new number is at least 1
        await PlayerMusicTest.Reconnect(pair);
        var oldPrefix = prefix.GetValue(client.System<TTSSystem>())!.ToString()!;
        var oldNumber = ulong.Parse(string.Concat(oldPrefix.Where(char.IsDigit)));

        // Skip to a number that begins with the old one instead of reconnecting that many times.
        // Three spare digits: clients of parallel tests may take a few numbers in between.
        await client.WaitPost(() => nextNumber.SetValue(null, oldNumber * 1000));
        await PlayerMusicTest.Reconnect(pair);

        await client.WaitAssertion(() =>
        {
            var system = client.System<TTSSystem>();
            var soundsBefore = client.EntMan.Count<AudioComponent>();

            Assert.DoesNotThrow(() => playVoice.Invoke(system, [new PlayTTSEvent(voiceBytes)]),
                $"the voice line was not loaded from {prefix.GetValue(system)} after {oldPrefix} was abandoned");
            Assert.That(client.EntMan.Count<AudioComponent>(), Is.EqualTo(soundsBefore + 1), "the voice line must be playing");
        });

        await pair.CleanReturnAsync();
    }
}
