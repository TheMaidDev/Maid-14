using Content.Shared._Maid.Hacking;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Maid.Hacking;

[UsedImplicitly]
public sealed class HackBoundUserInterface : BoundUserInterface
{
    private HackWindow? _window;

    public HackBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<HackWindow>();
        _window.LocalPlayer = EntMan.GetNetEntity(PlayerManager.LocalEntity);
        _window.OnRotate += (i, cw, seq, attempt) => SendMessage(new HackRotateMessage(i, cw, seq, attempt));
        _window.OnMinesweeperAction += (x, y, action) => SendMessage(new HackMinesweeperActionMessage(x, y, action));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is HackBuiState hack)
            _window?.UpdateState(hack);
    }
}
