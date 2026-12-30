using Content.Client.Lobby;
using Content.Client.UserInterface.Systems.Chat;
using Content.Shared._Maid.CVars;
using Content.Shared.Chat;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;

namespace Content.Client._Maid.TTS;

/// <summary>
/// Players keep one settings file for all servers, so somebody may come with silent TTS and think that there is none.
/// Tells them about it in the lobby chat, once.
/// </summary>
public sealed class TTSMutedNoticeSystem : EntitySystem
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IStateManager _state = default!;
    [Dependency] private readonly IUserInterfaceManager _ui = default!;

    /// <summary>
    /// Everything below is shown as 0% in the settings.
    /// </summary>
    private const float SilentVolume = 0.005f;

    /// <summary>
    /// Old builds did not play TTS at this volume (in decibels) and below.
    /// </summary>
    private const float OldSilentVolume = -20f;

    public override void Initialize()
    {
        base.Initialize();

        ConvertOldVolume();
        _state.OnStateChanged += OnStateChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _state.OnStateChanged -= OnStateChanged;
    }

    /// <summary>
    /// Old builds saved the same setting in decibels: 0 is the full volume and everything quieter is negative.
    /// </summary>
    private void ConvertOldVolume()
    {
        var volume = _cfg.GetCVar(MaidCVars.TTSVolume);
        if (volume >= 0f)
            return;

        _cfg.SetCVar(MaidCVars.TTSVolume, volume <= OldSilentVolume ? 0f : SharedAudioSystem.VolumeToGain(volume));
        _cfg.SaveToFile();
    }

    private void OnStateChanged(StateChangedEventArgs args)
    {
        if (args.NewState is not LobbyState
            || !_cfg.GetCVar(MaidCVars.TTSEnabled)
            || _cfg.GetCVar(MaidCVars.TTSVolume) >= SilentVolume
            || _cfg.GetCVar(MaidCVars.TTSMutedNoticeShown))
        {
            return;
        }

        // Looks the same as the message of the day.
        var message = Loc.GetString("tts-muted-notice");
        _ui.GetUIController<ChatUIController>()
            .ProcessChatMessage(new ChatMessage(ChatChannel.Server, message, message, NetEntity.Invalid, null));

        _cfg.SetCVar(MaidCVars.TTSMutedNoticeShown, true);
        _cfg.SaveToFile();
    }
}
