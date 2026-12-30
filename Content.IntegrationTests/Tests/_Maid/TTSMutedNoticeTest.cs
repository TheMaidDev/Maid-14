#nullable enable
using System.Linq;
using Content.Client.Lobby;
using Content.Client.UserInterface.Systems.Chat;
using Content.IntegrationTests.Pair;
using Content.Shared._Maid.CVars;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Localization;
using Robust.Shared.Network;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
/// Players who come with silent TTS must be told about it, and the volume saved by old builds must not turn into silence.
/// </summary>
[TestFixture]
public sealed class TTSMutedNoticeTest
{
    /// <param name="serverHasTts">Whether TTS is enabled on the server.</param>
    /// <param name="saved">What is written in the settings file of the player.</param>
    /// <param name="expected">The volume that the player must get.</param>
    /// <param name="noticed">Whether the player must be told about the silent TTS.</param>
    [TestCase(true, 1f, 1f, false, TestName = "FullVolume")]
    [TestCase(true, 0.15f, 0.15f, false, TestName = "QuietVolume")]
    [TestCase(true, 0f, 0f, true, TestName = "Muted")]
    [TestCase(false, 0f, 0f, false, TestName = "MutedButServerHasNoTts")]
    [TestCase(true, -8.239f, 0.15f, false, TestName = "OldQuietVolume")]
    [TestCase(true, -10000000f, 0f, true, TestName = "OldMuted")]
    public async Task NoticeInLobby(bool serverHasTts, float saved, float expected, bool noticed)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { InLobby = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var cfg = client.ResolveDependency<IConfigurationManager>();

        await server.WaitPost(() => server.CfgMan.SetCVar(MaidCVars.TTSEnabled, serverHasTts));
        await Leave(pair);
        await client.WaitPost(() =>
        {
            cfg.SetCVar(MaidCVars.TTSMutedNoticeShown, false);
            cfg.SetCVar(MaidCVars.TTSVolume, saved);
        });

        var before = await CountNotices(pair);
        await Join(pair);

        Assert.That(cfg.GetCVar(MaidCVars.TTSEnabled), Is.EqualTo(serverHasTts));
        Assert.That(cfg.GetCVar(MaidCVars.TTSVolume), Is.EqualTo(expected).Within(0.001f));
        Assert.That(await CountNotices(pair) - before, Is.EqualTo(noticed ? 1 : 0));

        // The second visit must stay quiet.
        await Leave(pair);
        await Join(pair);

        Assert.That(cfg.GetCVar(MaidCVars.TTSVolume), Is.EqualTo(expected).Within(0.001f));
        Assert.That(await CountNotices(pair) - before, Is.EqualTo(noticed ? 1 : 0));

        await pair.CleanReturnAsync();
    }

    private static async Task<int> CountNotices(TestPair pair)
    {
        var count = 0;
        await pair.Client.WaitPost(() =>
        {
            var text = pair.Client.ResolveDependency<ILocalizationManager>().GetString("tts-muted-notice");
            Assert.That(text, Is.Not.EqualTo("tts-muted-notice"));
            count = pair.Client.ResolveDependency<IUserInterfaceManager>()
                .GetUIController<ChatUIController>()
                .History
                .Count(entry => entry.Msg.Message == text);
        });
        return count;
    }

    private static async Task Leave(TestPair pair)
    {
        var state = pair.Client.ResolveDependency<IStateManager>();
        await pair.Client.WaitPost(() => pair.Client.ResolveDependency<IClientNetManager>().ClientDisconnect("For testing"));
        await pair.RunTicksSync(20);
        Assert.That(state.CurrentState, Is.Not.TypeOf<LobbyState>());
    }

    private static async Task Join(TestPair pair)
    {
        var state = pair.Client.ResolveDependency<IStateManager>();
        pair.Client.SetConnectTarget(pair.Server);
        await pair.Client.WaitPost(() => pair.Client.ResolveDependency<IClientNetManager>().ClientConnect(null!, 0, null!));
        await pair.RunTicksSync(30);
        Assert.That(state.CurrentState, Is.TypeOf<LobbyState>());
    }
}
