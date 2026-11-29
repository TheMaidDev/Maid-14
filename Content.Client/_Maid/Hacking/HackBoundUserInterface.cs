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
        _window.OnSubmit += rotations => SendMessage(new HackSubmitMessage(rotations));
        _window.OnMinesweeperSubmit += (x, y, revealed) => SendMessage(new HackMinesweeperSubmitMessage(x, y, revealed));
        _window.OnMineHit += (fx, fy, x, y) => SendMessage(new HackMineHitMessage(fx, fy, x, y));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is HackBuiState hack)
            _window?.UpdateState(hack);
    }
}
