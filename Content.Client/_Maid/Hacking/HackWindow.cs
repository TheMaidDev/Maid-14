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
    private readonly MinesweeperGridControl _mines = new();
    private readonly Label _timer = new() { HorizontalAlignment = HAlignment.Center };
    private readonly BoxContainer _game = new() { Orientation = BoxContainer.LayoutOrientation.Vertical };
    private readonly PanelContainer _locked;
    private readonly Label _lockedLabel;
    private TimeSpan _endTime;
    private bool _isLocked;
    private bool _hasPuzzle;
    private TimeSpan? _lockAt;
    private int _lastSize = -1;
    private HackGame _lastGame;

    public event Action<int, bool>? OnRotate;
    public event Action<int, int, byte>? OnMinesweeperAction;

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
        _mines.Margin = new Thickness(6);
        _mines.Visible = false;
        gridPanel.AddChild(_mines);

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
        _mines.Action += (x, y, action) => OnMinesweeperAction?.Invoke(x, y, action);
    }

    public void UpdateState(HackBuiState state)
    {
        _endTime = state.EndTime;
        _lockedLabel.Text = Loc.GetString(state.HackLocked ? "hack-locked-out" : "hack-access-restricted");
        if (state.LockedOut)
        {
            // A lost minesweeper board is shown to everybody for a moment before the lockout screen.
            if (state.Game == HackGame.Minesweeper && state.Lost && state.Cells.Length == state.Size * state.Size)
            {
                _grid.Visible = false;
                _mines.Visible = true;
                _mines.SetState(state.Size, state.Mines, state.Cells, true);
                _hasPuzzle = true;
                SetLocked(false);
                _mines.Interactive = false;
                _lockAt ??= _timing.CurTime + TimeSpan.FromSeconds(1.4);
                return;
            }

            SetLocked(true);
            return;
        }

        _lockAt = null;
        var sweeper = state.Game == HackGame.Minesweeper;
        _grid.Visible = !sweeper;
        _mines.Visible = sweeper;
        if (sweeper)
            _mines.SetState(state.Size, state.Mines, state.Cells, false);
        else
            _grid.SetPuzzle(state.Size, state.Types, state.Rotations);
        var wasLocked = _isLocked;
        _hasPuzzle = true;
        SetLocked(false);
        UpdateTimer();

        // Both games push state after every shared move; only re-fit the window when the board changes shape.
        if (wasLocked || state.Size != _lastSize || state.Game != _lastGame)
        {
            _lastSize = state.Size;
            _lastGame = state.Game;
            SetSize = Vector2.Zero;
            InvalidateMeasure();
        }
    }

    private void SetLocked(bool locked)
    {
        _isLocked = locked;
        _locked.Visible = locked;
        _game.Visible = !locked;
        _grid.Interactive = !locked;
        _mines.Interactive = !locked;
        if (locked)
        {
            // Keep the window the same size as the last puzzle so the black panel fills it.
            _locked.MinSize = _hasPuzzle ? (_mines.Visible ? _mines.MinSize : _grid.MinSize) + new Vector2(12, 60) : new Vector2(300, 200);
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
        if (_lockAt is { } at && _timing.CurTime >= at)
        {
            _lockAt = null;
            SetLocked(true);
            return;
        }

        if (_hasPuzzle && !_isLocked && _lockAt == null)
            UpdateTimer();
    }
}
