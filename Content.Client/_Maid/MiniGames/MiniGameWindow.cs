using System.Numerics;
using Robust.Client.UserInterface.CustomControls;
using Content.Client.Stylesheets;
using Content.Shared._Maid.MiniGames;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client._Maid.MiniGames;

public sealed class MiniGameWindow : DefaultWindow
{
    [Dependency] private readonly IGameTiming _timing = default!;

    private readonly PipeGridControl _grid = new();
    private readonly MinesweeperGridControl _mines = new();
    private readonly Label _timer = new() { HorizontalAlignment = HAlignment.Center };
    private readonly BoxContainer _game = new() { Orientation = BoxContainer.LayoutOrientation.Vertical };
    private readonly PanelContainer _locked;
    private readonly Label _lockedLabel;
    private readonly PanelContainer _success;
    private readonly PanelContainer _frame;
    private readonly PanelContainer _timerPanel;
    private readonly PanelContainer _gridPanel;
    private MiniGameStyle? _style;
    private MiniGameStylePalette _palette = MiniGameStylePalette.Nanotrasen;
    private bool _solved;
    private TimeSpan? _closeAt;
    private TimeSpan _endTime;
    private bool _isLocked;
    private bool _hasPuzzle;
    private TimeSpan? _lockAt;
    private int _lossAttempt = -1;

    /// <summary>A state this much older than its mine hit means the viewer joined late and catches up.</summary>
    private static readonly TimeSpan LossLateJoin = TimeSpan.FromSeconds(0.5);
    private int _lastSize = -1;
    private MiniGameType _lastGame;

    /// <summary>(tile index, clockwise, sequence number, attempt).</summary>
    public event Action<int, bool, int, int>? OnRotate;

    /// <summary>The local player's entity, used to find this player's acks in <see cref="MiniGameBuiState.RotateAcks"/>.</summary>
    public NetEntity? LocalPlayer;
    public event Action<int, int, byte>? OnMinesweeperAction;

    /// <summary>A mine of the loss animation exploded (play the muffled sound).</summary>
    public event Action? OnMineExploded;

    public MiniGameWindow()
    {
        IoCManager.InjectDependencies(this);
        Title = Loc.GetString("minigame-window-title");

        _locked = new PanelContainer
        {
            Margin = new Thickness(4),
            Visible = false,
            VerticalExpand = true,
            HorizontalExpand = true,
        };
        _lockedLabel = new Label
        {
            Text = Loc.GetString("minigame-game-over"),
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
        };
        _locked.AddChild(_lockedLabel);

        // Success overlay: dims the final board, shows a green banner and swallows clicks until the window closes.
        _success = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat { BackgroundColor = Color.Black.WithAlpha(0.6f) },
            Margin = new Thickness(4),
            Visible = false,
            VerticalExpand = true,
            HorizontalExpand = true,
            MouseFilter = MouseFilterMode.Stop,
        };
        _success.AddChild(new Label
        {
            Text = Loc.GetString("minigame-solved"),
            FontColorOverride = MiniGameStylePalette.Success,
            StyleClasses = { StyleNano.StyleClassLabelHeadingBigger },
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
        });

        // Frame and inset panels for the timer and the grid; their boxes come from the style palette (ApplyStyle).
        var timerPanel = _timerPanel = new PanelContainer
        {
            HorizontalExpand = true,
            Margin = new Thickness(0, 0, 0, 6),
        };
        _timer.Margin = new Thickness(8, 4);
        timerPanel.AddChild(_timer);

        var gridPanel = _gridPanel = new PanelContainer
        {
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

        var frame = _frame = new PanelContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            Margin = new Thickness(4),
        };
        var root = new Control { MinSize = new Vector2(200, 200) };
        root.AddChild(_game);
        root.AddChild(_locked);
        root.AddChild(_success);
        frame.AddChild(root);
        Contents.AddChild(frame);

        _grid.Rotated += (i, cw, seq, attempt) => OnRotate?.Invoke(i, cw, seq, attempt);
        _mines.Action += (x, y, action) => OnMinesweeperAction?.Invoke(x, y, action);
        _mines.Exploded += () => OnMineExploded?.Invoke();
        ApplyStyle(MiniGameStyle.Nanotrasen);
    }

    /// <summary>
    /// Recolours the whole window (title bar, frame, panels, both boards) for <paramref name="style"/>.
    /// Cheap no-op when the style is unchanged, so it can run on every state.
    /// </summary>
    public void ApplyStyle(MiniGameStyle style)
    {
        if (_style == style)
            return;

        _style = style;
        var p = _palette = MiniGameStylePalette.For(style);

        // Title bar and window background: DefaultWindow exposes its header and title label to subclasses;
        // overrides win over the stylesheet's windowHeader/windowPanel/windowTitle rules for this window only.
        WindowHeader.PanelOverride = new StyleBoxFlat
        {
            BackgroundColor = p.Header,
            BorderColor = p.HeaderBorder,
            BorderThickness = new Thickness(0, 0, 0, 2),
        };
        TitleLabel.FontColorOverride = p.HeaderText;
        foreach (var child in Children)
        {
            if (child is PanelContainer panel && panel.HasStyleClass(StyleClassWindowPanel))
                panel.PanelOverride = MiniGameStylePalette.Box(p.WindowBackground, p.WindowBorder, 2, 0);
        }

        // Same content margins as the Maid textured (6) and transparent (8) panels they replace: sizes do not change.
        _frame.PanelOverride = MiniGameStylePalette.Box(p.Frame, p.FrameBorder, 1, 6);
        _timerPanel.PanelOverride = MiniGameStylePalette.Box(p.Panel, p.PanelBorder, 1, 8);
        _gridPanel.PanelOverride = MiniGameStylePalette.Box(p.Panel, p.PanelBorder, 1, 8);
        _locked.PanelOverride = MiniGameStylePalette.Box(p.LockPanel, p.Accent, 1, 0);
        _lockedLabel.FontColorOverride = p.LockText;

        _grid.SetPalette(p);
        _mines.SetPalette(p);
        UpdateTimerColor();
    }

    public void UpdateState(MiniGameBuiState state)
    {
        ApplyStyle(state.Style);

        if (state.Solved)
        {
            ShowSuccess(state);
            return;
        }

        // After a success only the close (by us or the server) is expected; ignore anything else.
        if (_solved)
            return;

        _endTime = state.EndTime;
        _lockedLabel.Text = Loc.GetString(state.RetriesExhausted ? "minigame-no-tries" : "minigame-game-over");
        if (state.LockedOut)
        {
            // A lost minesweeper board plays the explosion sequence for everybody before the lockout screen.
            if (state.Game == MiniGameType.Minesweeper && state.Lost && state.Cells.Length == state.Size * state.Size)
            {
                // Sequence already over for this board: a late re-push must not bring the board back.
                if (_lossAttempt == state.Attempt && _lockAt == null)
                {
                    SetLocked(true);
                    return;
                }

                var wasLockedBefore = _isLocked;
                _grid.Visible = false;
                _mines.Visible = true;
                _mines.SetState(state.Size, state.Mines, state.Cells, true);
                _hasPuzzle = true;
                SetLocked(false);
                _mines.Interactive = false;

                // Re-pushes of the same lost board (someone joined) must not restart the sequence.
                if (_lossAttempt != state.Attempt)
                {
                    _lossAttempt = state.Attempt;
                    // The client clock is not the server's: a fresh hit starts now; a late joiner catches up instead.
                    var now = _timing.CurTime;
                    var start = now - state.LossStart > LossLateJoin ? state.LossStart : now;
                    _mines.StartLossAnimation(start);
                    _lockAt = start + MiniGameBuiState.LossDisplayTime;
                }

                if (wasLockedBefore || state.Size != _lastSize || state.Game != _lastGame)
                {
                    _lastSize = state.Size;
                    _lastGame = state.Game;
                    FitToContent();
                }

                return;
            }

            SetLocked(true);
            return;
        }

        _lockAt = null;
        _lossAttempt = -1;
        var sweeper = state.Game == MiniGameType.Minesweeper;
        _grid.Visible = !sweeper;
        _mines.Visible = sweeper;
        if (sweeper)
            _mines.SetState(state.Size, state.Mines, state.Cells, false);
        else
            _grid.SetPuzzle(state.Size, state.Types, state.Rotations, state.Ends, state.Attempt, AckFor(state));
        var wasLocked = _isLocked;
        _hasPuzzle = true;
        SetLocked(false);
        UpdateTimer();

        // Both games push state after every shared move; only re-fit the window when the board changes shape.
        if (wasLocked || state.Size != _lastSize || state.Game != _lastGame)
        {
            _lastSize = state.Size;
            _lastGame = state.Game;
            FitToContent();
        }
    }

    private int AckFor(MiniGameBuiState state)
    {
        return LocalPlayer is { } me && state.RotateAcks.TryGetValue(me, out var ack) ? ack : -1;
    }

    /// <summary>
    /// Final state of a successful hack: the board as it was solved (if any) stays visible under a green banner,
    /// input is blocked and the window closes itself after <see cref="MiniGameBuiState.SuccessDisplayTime"/>.
    /// </summary>
    private void ShowSuccess(MiniGameBuiState state)
    {
        if (_solved)
            return;

        _solved = true;
        _lockAt = null;
        var n = state.Size * state.Size;
        if (!state.LockedOut && state.Size > 0)
        {
            var sweeper = state.Game == MiniGameType.Minesweeper;
            if (sweeper && state.Cells.Length == n)
            {
                _grid.Visible = false;
                _mines.Visible = true;
                _mines.SetState(state.Size, state.Mines, state.Cells, false);
                _hasPuzzle = true;
                SetLocked(false);
            }
            else if (!sweeper && state.Types.Length == n && state.Rotations.Length == n)
            {
                _mines.Visible = false;
                _grid.Visible = true;
                _grid.SetPuzzle(state.Size, state.Types, state.Rotations, state.Ends, state.Attempt, -1, final: true);
                _hasPuzzle = true;
                SetLocked(false);
            }

            if (state.Size != _lastSize || state.Game != _lastGame)
            {
                _lastSize = state.Size;
                _lastGame = state.Game;
                FitToContent();
            }
        }

        _grid.Interactive = false;
        _mines.Interactive = false;
        _success.Visible = true;
        _closeAt = _timing.CurTime + MiniGameBuiState.SuccessDisplayTime;
    }

    /// <summary>
    /// Sizes the window to its content (timer, board, padding) and makes that the minimum size, so the board is never
    /// clipped. Keeps the window centre where it was and the window on screen.
    /// Note: <c>SetSize = Vector2.Zero</c> would force a zero size (clamped to the window minimum), not "auto";
    /// NaN is the engine's "unset" value.
    /// </summary>
    private void FitToContent()
    {
        // Before the first layout pass Size is still zero: the open call measured and positioned the window (at the
        // saved position) without the board, so there is no meaningful old size to keep the centre of.
        var unmeasured = Size == Vector2.Zero;
        var oldSize = Size;
        var oldPos = Position;
        SetSize = new Vector2(float.NaN, float.NaN);
        MinSize = Vector2.Zero;
        Measure(Vector2Helpers.Infinity);
        var desired = DesiredSize;
        MinSize = desired;

        if (Parent == null || unmeasured)
            return;

        var pos = oldPos + (oldSize - desired) / 2;
        pos = Vector2.Clamp(pos, Vector2.Zero, Vector2.Max(Vector2.Zero, Parent.Size - desired));
        LayoutContainer.SetPosition(this, pos);
    }

    private void SetLocked(bool locked)
    {
        if (locked && !_isLocked)
        {
            // Keep the window the same size as the last puzzle so the black panel fills it.
            var last = _game.DesiredSize - new Vector2(_locked.Margin.SumHorizontal, _locked.Margin.SumVertical);
            _locked.MinSize = _hasPuzzle && last.X > 0 && last.Y > 0 ? last : new Vector2(300, 200);
        }

        // The lock panel replaces the board: the clock must not stay frozen above it.
        if (locked)
            SetTimerSeconds(0);

        _isLocked = locked;
        _locked.Visible = locked;
        _game.Visible = !locked;
        _grid.Interactive = !locked;
        _mines.Interactive = !locked;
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

        SetTimerSeconds((int) Math.Ceiling(remaining.TotalSeconds));
        _timerWarning = remaining.TotalSeconds < 10;
        UpdateTimerColor();
    }

    /// <summary>Label text changes invalidate the layout, so it is only set when the shown second changes.</summary>
    private void SetTimerSeconds(int total)
    {
        if (total == _shownSeconds)
            return;

        _shownSeconds = total;
        var text = $"{total / 60:00}:{total % 60:00}";
        _timer.Text = Loc.GetString("minigame-time-left", ("time", text));
    }

    private int _shownSeconds = -1;

    private bool _timerWarning;

    private void UpdateTimerColor()
    {
        _timer.FontColorOverride = _timerWarning ? _palette.TimerWarning : _palette.Text;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_solved)
        {
            if (_closeAt is { } close && _timing.CurTime >= close)
            {
                _closeAt = null;
                Close();
            }

            return;
        }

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
