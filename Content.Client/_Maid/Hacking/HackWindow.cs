using System.Numerics;
using Robust.Client.UserInterface.CustomControls;
using Content.Client.Stylesheets;
using Content.Shared._Maid.Hacking;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Shared.IoC;
using Robust.Shared.Timing;

namespace Content.Client._Maid.Hacking;

public sealed class HackWindow : DefaultWindow
{
    [Dependency] private readonly IGameTiming _timing = default!;

    private readonly PipeGridControl _grid = new();
    private readonly Label _timer = new() { HorizontalAlignment = HAlignment.Center };
    private readonly BoxContainer _game = new() { Orientation = BoxContainer.LayoutOrientation.Vertical };
    private readonly PanelContainer _locked;
    private readonly Label _lockedLabel;
    private TimeSpan _endTime;
    private bool _isLocked;
    private bool _hasPuzzle;

    public event Action<int, bool>? OnRotate;

    public HackWindow()
    {
        IoCManager.InjectDependencies(this);
        Title = Loc.GetString("hack-window-title");

        _locked = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat { BackgroundColor = Color.Black },
            Margin = new Thickness(4),
            Visible = false,
            VerticalExpand = true,
            HorizontalExpand = true,
        };
        _lockedLabel = new Label
        {
            Text = Loc.GetString("hack-access-restricted"),
            FontColorOverride = Color.Red,
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
        };
        _locked.AddChild(_lockedLabel);

        // Maid styling: textured frame, inset panels for the timer and the grid.
        var timerPanel = new PanelContainer
        {
            StyleClasses = { StyleNano.StyleClassMaidTransparentBackground },
            HorizontalExpand = true,
            Margin = new Thickness(0, 0, 0, 6),
        };
        _timer.Margin = new Thickness(8, 4);
        timerPanel.AddChild(_timer);

        var gridPanel = new PanelContainer
        {
            StyleClasses = { StyleNano.StyleClassMaidTransparentBackground },
            HorizontalAlignment = HAlignment.Center,
        };
        _grid.Margin = new Thickness(6);
        gridPanel.AddChild(_grid);

        _game.Margin = new Thickness(6);
        _game.AddChild(timerPanel);
        _game.AddChild(gridPanel);

        var frame = new PanelContainer
        {
            StyleClasses = { StyleNano.StyleClassMaidTexturedBackground },
            HorizontalExpand = true,
            VerticalExpand = true,
            Margin = new Thickness(4),
        };
        var root = new Control { MinSize = new Vector2(200, 200) };
        root.AddChild(_game);
        root.AddChild(_locked);
        frame.AddChild(root);
        Contents.AddChild(frame);

        _grid.Rotated += (i, cw) => OnRotate?.Invoke(i, cw);
    }

    public void UpdateState(HackBuiState state)
    {
        _endTime = state.EndTime;
        if (state.LockedOut)
        {
            SetLocked(true);
            return;
        }

        _grid.SetPuzzle(state.Size, state.Types, state.Rotations);
        _hasPuzzle = true;
        SetLocked(false);
        UpdateTimer();
        // Resize the window to fit the (possibly different sized) grid.
        SetSize = Vector2.Zero;
        InvalidateMeasure();
    }

    private void SetLocked(bool locked)
    {
        _isLocked = locked;
        _locked.Visible = locked;
        _game.Visible = !locked;
        _grid.Interactive = !locked;
        if (locked)
        {
            // Keep the window the same size as the last puzzle so the black panel fills it.
            _locked.MinSize = _hasPuzzle ? _grid.MinSize + new Vector2(12, 60) : new Vector2(300, 200);
        }
    }

    private void UpdateTimer()
    {
        var remaining = _endTime - _timing.CurTime;
        if (remaining <= TimeSpan.Zero)
        {
            if (_hasPuzzle && !_isLocked)
                SetLocked(true);
            remaining = TimeSpan.Zero;
        }

        var total = (int) Math.Ceiling(remaining.TotalSeconds);
        var text = $"{total / 60:00}:{total % 60:00}";
        _timer.Text = Loc.GetString("hack-time-left", ("time", text));
        _timer.FontColorOverride = remaining.TotalSeconds < 10 ? Color.Red : null;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_hasPuzzle && !_isLocked)
            UpdateTimer();
    }
}
