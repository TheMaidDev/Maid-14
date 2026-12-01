using Content.Shared._Maid.MiniGames;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Client._Maid.MiniGames;

[UsedImplicitly]
public sealed class MiniGameBoundUserInterface : BoundUserInterface
{
    [Dependency] private readonly IRobustRandom _random = default!;

    /// <summary>Distant small blast, played quiet and pitched down so it sounds muffled (inside the lock).</summary>
    private static readonly SoundSpecifier MineSound = new SoundPathSpecifier("/Audio/Effects/explosionsmallfar.ogg");

    private MiniGameWindow? _window;

    public MiniGameBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<MiniGameWindow>();
        _window.LocalPlayer = EntMan.GetNetEntity(PlayerManager.LocalEntity);
        // The prototype's style is known locally, so the window opens in the right colours before the first state;
        // MiniGameBuiState.Style stays authoritative (e.g. an entity whose style was changed on the server).
        if (EntMan.TryGetComponent<MiniGameComponent>(Owner, out var hackable))
            _window.ApplyStyle(hackable.Style);
        _window.OnRotate += (i, cw, seq, attempt) => SendMessage(new MiniGameRotateMessage(i, cw, seq, attempt));
        _window.OnMinesweeperAction += (x, y, action) => SendMessage(new MiniGameMinesweeperActionMessage(x, y, action));
        _window.OnMineExploded += PlayMineSound;
    }

    private void PlayMineSound()
    {
        var audioParams = AudioParams.Default.WithVolume(-10f).WithPitchScale(0.7f + _random.NextFloat() * 0.15f);
        EntMan.System<SharedAudioSystem>().PlayGlobal(MineSound, Filter.Local(), false, audioParams);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is MiniGameBuiState hack)
            _window?.UpdateState(hack);
    }
}
