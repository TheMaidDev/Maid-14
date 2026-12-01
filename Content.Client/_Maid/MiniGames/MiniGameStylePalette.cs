using Content.Shared._Maid.MiniGames;
using Robust.Client.Graphics;
using Robust.Shared.Maths;

namespace Content.Client._Maid.MiniGames;

/// <summary>
/// Colour scheme of the hacking window for one <see cref="MiniGameStyle"/>: window chrome, panels and both game boards.
/// The success banner (green) and the Minesweeper explosion colours are the same in every style on purpose.
/// </summary>
public sealed class MiniGameStylePalette
{
    // Window chrome.
    public required Color WindowBackground { get; init; }
    public required Color WindowBorder { get; init; }
    public required Color Header { get; init; }
    public required Color HeaderBorder { get; init; }
    public required Color HeaderText { get; init; }

    // Inner frame and inset panels (timer, board).
    public required Color Frame { get; init; }
    public required Color FrameBorder { get; init; }
    public required Color Panel { get; init; }
    public required Color PanelBorder { get; init; }
    public required Color Text { get; init; }
    public required Color TimerWarning { get; init; }
    public required Color Accent { get; init; }

    // Lock panel ("access restricted" / "security lockdown").
    public required Color LockPanel { get; init; }
    public required Color LockText { get; init; }

    // Pipes.
    public required Color PipeCell { get; init; }
    public required Color PipeEmpty { get; init; }
    public required Color PipeGridLine { get; init; }
    /// <summary>Pipe tile colours, a per-style pick from the station pipe palette.</summary>
    public required Color[] Pipes { get; init; }
    public required Color SourceIdle { get; init; }
    public required Color SinkIdle { get; init; }

    // Minesweeper.
    public required Color Covered { get; init; }
    public required Color CoveredLight { get; init; }
    public required Color CoveredDark { get; init; }
    public required Color Open { get; init; }
    public required Color MineGridLine { get; init; }
    public required Color Counter { get; init; }
    public required Color CounterBackground { get; init; }

    /// <summary>Reserved for a faction logo in the window (texture path). Not used yet: no logo is drawn.</summary>
    public string? LogoPath { get; init; }

    /// <summary>Connected pipe ends and the success banner: green in every style.</summary>
    public static readonly Color Success = Color.LimeGreen;

    public static readonly MiniGameStylePalette Nanotrasen = new()
    {
        WindowBackground = Color.FromHex("#0b2239"),
        WindowBorder = Color.FromHex("#3a78b5"),
        Header = Color.FromHex("#0f2b46"),
        HeaderBorder = Color.FromHex("#4f9ad8"),
        HeaderText = Color.FromHex("#e8f3ff"),
        Frame = Color.FromHex("#0f2b46"),
        FrameBorder = Color.FromHex("#2c5d8a"),
        Panel = Color.FromHex("#081a2c"),
        PanelBorder = Color.FromHex("#24507a"),
        Text = Color.FromHex("#d6e9ff"),
        TimerWarning = Color.FromHex("#ff4d4d"),
        Accent = Color.FromHex("#5fb4ff"),
        LockPanel = Color.FromHex("#040c16"),
        LockText = Color.FromHex("#ff4d4d"),
        PipeCell = Color.FromHex("#0c1e33"),
        PipeEmpty = Color.FromHex("#061220"),
        PipeGridLine = Color.FromHex("#24496e"),
        Pipes = new[]
        {
            Color.FromHex("#0055cc"), // distro
            Color.FromHex("#03fcd3"), // air
            Color.FromHex("#3a8bff"), // blue, lifted off the navy background
            Color.FromHex("#FFFFFF"), // white
            Color.FromHex("#3AB334"), // green
            Color.FromHex("#B3A234"), // yellow
        },
        SourceIdle = Color.Orange,
        SinkIdle = Color.Cyan,
        Covered = Color.FromHex("#3d5f85"),
        CoveredLight = Color.FromHex("#7fa6d1"),
        CoveredDark = Color.FromHex("#1c3350"),
        Open = Color.FromHex("#0a1a2b"),
        MineGridLine = Color.FromHex("#04101c"),
        Counter = Color.FromHex("#5fd4ff"),
        CounterBackground = Color.FromHex("#02070d"),
    };

    public static readonly MiniGameStylePalette Syndicate = new()
    {
        WindowBackground = Color.FromHex("#2a0508"),
        WindowBorder = Color.FromHex("#b5121b"),
        Header = Color.FromHex("#3a070b"),
        HeaderBorder = Color.FromHex("#b5121b"),
        HeaderText = Color.FromHex("#ffd6d6"),
        Frame = Color.FromHex("#1a0305"),
        FrameBorder = Color.FromHex("#7a0c12"),
        Panel = Color.FromHex("#0c0102"),
        PanelBorder = Color.FromHex("#5e0a0f"),
        Text = Color.FromHex("#ffc9c9"),
        TimerWarning = Color.FromHex("#ffd23a"), // amber: red would vanish in the red scheme
        Accent = Color.FromHex("#b5121b"),
        LockPanel = Color.FromHex("#050000"),
        LockText = Color.FromHex("#ff2a2a"),
        PipeCell = Color.FromHex("#160406"),
        PipeEmpty = Color.FromHex("#080102"),
        PipeGridLine = Color.FromHex("#4a0c10"),
        Pipes = new[]
        {
            Color.FromHex("#FF1212"), // red
            Color.FromHex("#c41a1a"), // waste, lifted off the dark red background
            Color.FromHex("#947507"), // mix
            Color.FromHex("#B3A234"), // yellow
            Color.FromHex("#FFFFFF"), // white
            Color.FromHex("#9a9a9a"), // grey
        },
        SourceIdle = Color.Orange,
        SinkIdle = Color.FromHex("#ff9a9a"),
        Covered = Color.FromHex("#5a1a1e"),
        CoveredLight = Color.FromHex("#9a3a40"),
        CoveredDark = Color.FromHex("#2a080b"),
        Open = Color.FromHex("#120304"),
        MineGridLine = Color.FromHex("#060001"),
        Counter = Color.FromHex("#ff2a1a"),
        CounterBackground = Color.Black,
    };

    private static readonly Dictionary<MiniGameStyle, MiniGameStylePalette> Palettes = new()
    {
        [MiniGameStyle.Nanotrasen] = Nanotrasen,
        [MiniGameStyle.Syndicate] = Syndicate,
    };

    /// <summary>Palette of <paramref name="style"/>; false for a style without one.</summary>
    public static bool TryGet(MiniGameStyle style, out MiniGameStylePalette palette)
    {
        return Palettes.TryGetValue(style, out palette!);
    }

    /// <summary>Palette of <paramref name="style"/>, Nanotrasen for an unknown value.</summary>
    public static MiniGameStylePalette For(MiniGameStyle style)
    {
        return TryGet(style, out var palette) ? palette : Nanotrasen;
    }

    /// <summary>Flat panel with a border; content margin keeps the layout of the textured Maid panels it replaces.</summary>
    public static StyleBoxFlat Box(Color background, Color border, float borderThickness, float contentMargin)
    {
        var box = new StyleBoxFlat
        {
            BackgroundColor = background,
            BorderColor = border,
            BorderThickness = new Thickness(borderThickness),
        };
        box.SetContentMarginOverride(StyleBox.Margin.All, contentMargin);
        return box;
    }
}
