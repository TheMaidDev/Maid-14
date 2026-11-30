using System.Numerics;
using Content.Shared._Maid.Hacking;
using Content.Shared.Input;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.IoC;
using Robust.Shared.Timing;

namespace Content.Client._Maid.Hacking;

/// <summary>
/// Minesweeper board with a mine counter and a smiley, drawn procedurally (no texture assets).
/// Controls: LMB reveals; RMB cycles flag -> "?" -> clear; MMB, or LMB on a satisfied number, chords.
/// A lost board plays the loss animation (<see cref="StartLossAnimation"/>): the mines explode one by one.
/// </summary>
public sealed class MinesweeperGridControl : Control
{
    [Dependency] private readonly IResourceCache _cache = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    public enum Face : byte { Smile, Oh, Dead, Cool }

    private const float HeaderH = 40f;
    private const float BoardPad = 6f;

    private static readonly Color Covered = new(0.42f, 0.46f, 0.52f);
    private static readonly Color CoveredLight = new(0.66f, 0.71f, 0.78f);
    private static readonly Color CoveredDark = new(0.2f, 0.23f, 0.27f);
    private static readonly Color Open = new(0.09f, 0.11f, 0.14f);
    private static readonly Color GridLine = new(0.04f, 0.05f, 0.06f);
    private static readonly Color FlagRed = Color.FromHex("#e02020");
    private static readonly Color MineDark = Color.FromHex("#101010");
    private static readonly Color Lcd = Color.FromHex("#ff2a1a");
    private static readonly Color FaceYellow = Color.FromHex("#ffd83a");
    private static readonly Color Scorched = new(0.24f, 0.1f, 0.04f);
    private static readonly Color BlastOuter = new(1f, 0.42f, 0.08f);
    private static readonly Color BlastInner = new(1f, 0.86f, 0.32f);

    /// <summary>Explosions that started longer ago than this are not voiced (a late viewer catching up).</summary>
    private static readonly TimeSpan SoundStale = TimeSpan.FromSeconds(0.3);
    /// <summary>Minimum gap between two explosion sounds, so large boards do not stack dozens of them.</summary>
    private static readonly TimeSpan SoundGap = TimeSpan.FromSeconds(0.1);

    // Classic palette, brightened to be readable on the dark background.
    private static readonly Color[] NumberColors =
    {
        Color.Transparent,
        Color.FromHex("#4a7dff"), // 1 blue
        Color.FromHex("#2fb344"), // 2 green
        Color.FromHex("#ff4a4a"), // 3 red
        Color.FromHex("#6a5be0"), // 4 dark blue
        Color.FromHex("#c0392b"), // 5 maroon
        Color.FromHex("#1fb5b5"), // 6 teal
        Color.FromHex("#d0d0d0"), // 7 black -> light
        Color.FromHex("#9a9a9a"), // 8 gray
    };

    private int _size;
    private int _mineCount;
    private byte[] _cells = Array.Empty<byte>();
    private bool _lost;
    private bool _pressing;
    private readonly Dictionary<(string, int), VectorFont> _fonts = new();
    private static readonly Vector2[] FlagTri = new Vector2[3];
    private static readonly float[] Signs = { -1f, 1f };

    // Loss animation: per cell the explosion time in seconds after _lossStart (-1 = no explosion).
    private TimeSpan? _lossStart;
    private float[] _explodeAt = Array.Empty<float>();
    private List<int> _explosionOrder = new();
    private int _nextSound;
    private TimeSpan _lastSound;

    public bool Interactive = true;

    /// <summary>One move on the shared board: cell x, y and a <c>MinesweeperPuzzle.Action*</c> value.</summary>
    public event Action<int, int, byte>? Action;

    /// <summary>A mine of the loss animation exploded and should be voiced (rate-limited).</summary>
    public event Action? Exploded;

    public MinesweeperGridControl()
    {
        IoCManager.InjectDependencies(this);
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
    }

    private static float CellFor(int size) => size switch
    {
        <= 8 => 40f,
        <= 12 => 32f,
        _ => 28f,
    };

    /// <summary>Applies the authoritative shared board pushed by the server.</summary>
    public void SetState(int size, int mines, byte[] cells, bool lost)
    {
        if (size != _size)
        {
            var cell = CellFor(size);
            MinSize = new Vector2(size * cell + BoardPad * 2, size * cell + HeaderH + BoardPad * 2);
        }

        _size = size;
        _mineCount = mines;
        _cells = cells.Length == size * size ? cells : new byte[size * size];
        if (cells.Length != size * size)
            Array.Fill(_cells, MinesweeperPuzzle.CellCovered);
        _lost = lost;
        if (!lost)
            _lossStart = null;
    }

    /// <summary>
    /// Plays the explosion sequence of the current lost board, starting at <paramref name="start"/> (client time):
    /// the hit mine first, then the others outwards (<see cref="MinesweeperPuzzle.ExplosionOrder"/>), the whole
    /// sequence bounded by <see cref="MinesweeperPuzzle.ExplosionSpread"/>. Mines stay covered until they explode.
    /// </summary>
    public void StartLossAnimation(TimeSpan start)
    {
        _lossStart = start;
        _explosionOrder = MinesweeperPuzzle.ExplosionOrder(_size, _cells);
        _explodeAt = new float[_cells.Length];
        Array.Fill(_explodeAt, -1f);
        var interval = MinesweeperPuzzle.ExplosionInterval(_explosionOrder.Count);
        for (var k = 0; k < _explosionOrder.Count; k++)
            _explodeAt[_explosionOrder[k]] = k * interval;
        _nextSound = 0;
        _lastSound = TimeSpan.Zero;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_lossStart is not { } start)
            return;

        var now = _timing.CurTime;
        while (_nextSound < _explosionOrder.Count)
        {
            var at = start + TimeSpan.FromSeconds(_explodeAt[_explosionOrder[_nextSound]]);
            if (at > now)
                break;

            _nextSound++;
            if (now - at > SoundStale || now - _lastSound < SoundGap)
                continue;
            _lastSound = now;
            Exploded?.Invoke();
        }
    }

    /// <summary>Seconds since the loss animation started, or null without one.</summary>
    private float? LossElapsed => _lossStart is { } start ? (float) (_timing.CurTime - start).TotalSeconds : null;

    private VectorFont GetFont(string path, int size)
    {
        if (!_fonts.TryGetValue((path, size), out var font))
            _fonts[(path, size)] = font = new VectorFont(_cache.GetResource<FontResource>(path), size);
        return font;
    }

    private int Flags()
    {
        var c = 0;
        foreach (var m in _cells)
        {
            if (m == MinesweeperPuzzle.CellFlag)
                c++;
        }

        return c;
    }

    private bool TryCell(Vector2 pixelPos, out int x, out int y)
    {
        var scale = UIScale;
        var cell = CellFor(_size) * scale;
        var p = pixelPos - new Vector2(BoardPad * scale, (HeaderH + BoardPad) * scale);
        x = (int) Math.Floor(p.X / cell);
        y = (int) Math.Floor(p.Y / cell);
        return p.X >= 0 && p.Y >= 0 && x < _size && y < _size;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (!Interactive || _size <= 0 || _lost)
            return;

        var left = args.Function == EngineKeyFunctions.UIClick;
        var right = args.Function == EngineKeyFunctions.UIRightClick;
        var middle = args.Function == ContentKeyFunctions.MouseMiddle;
        if (!left && !right && !middle)
            return;

        if (!TryCell(args.RelativePixelPosition, out var x, out var y))
            return;

        args.Handle();
        var cellValue = _cells[y * _size + x];
        var number = cellValue <= 8;

        if (right)
        {
            if (!number)
                Action?.Invoke(x, y, MinesweeperPuzzle.ActionMark);
            return;
        }

        _pressing = true;
        if (middle || (left && number))
            Action?.Invoke(x, y, MinesweeperPuzzle.ActionChord);
        else
            Action?.Invoke(x, y, MinesweeperPuzzle.ActionReveal);
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        _pressing = false;
    }

    private Face CurrentFace => _lost ? Face.Dead : _pressing ? Face.Oh : Face.Smile;

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        if (_size <= 0)
            return;

        var s = UIScale;
        var cell = CellFor(_size) * s;
        var m = BoardPad * s;
        var gridW = cell * _size;
        var top = (HeaderH + BoardPad) * s;

        DrawHeader(handle, s, m, gridW);

        var elapsed = LossElapsed;
        for (var y = 0; y < _size; y++)
        {
            for (var x = 0; x < _size; x++)
                DrawCell(handle, x, y, UIBox2.FromDimensions(m + x * cell, top + y * cell, cell, cell), s, elapsed);
        }

        // Blasts in a second pass: they spill over neighbouring cells.
        if (elapsed is not { } t)
            return;
        foreach (var i in _explosionOrder)
        {
            var p = (t - _explodeAt[i]) / MinesweeperPuzzle.ExplosionDuration;
            if (p < 0 || p >= 1)
                continue;
            var r = UIBox2.FromDimensions(m + i % _size * cell, top + i / _size * cell, cell, cell);
            DrawBlast(handle, r.Center, cell, p);
        }
    }

    /// <summary>One procedural explosion at progress <paramref name="p"/> (0..1): white flash, fireball, sparks.</summary>
    private static void DrawBlast(DrawingHandleScreen handle, Vector2 c, float cell, float p)
    {
        var ease = 1f - (1f - p) * (1f - p);
        var fade = 1f - p;
        var r = cell * (0.25f + 0.85f * ease);
        handle.DrawCircle(c, r, BlastOuter.WithAlpha(0.85f * fade));
        handle.DrawCircle(c, r * 0.65f, BlastInner.WithAlpha(fade));
        if (p < 0.35f)
            handle.DrawCircle(c, r * 0.4f, Color.White.WithAlpha(1f - p / 0.35f));

        for (var k = 0; k < 8; k++)
        {
            var a = k * MathF.PI / 4 + 0.3f;
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            handle.DrawLine(c + dir * r * 0.8f, c + dir * r * 1.25f, BlastInner.WithAlpha(fade));
        }
    }

    private void DrawHeader(DrawingHandleScreen handle, float s, float m, float gridW)
    {
        var h = (HeaderH - 6) * s;
        var remaining = _mineCount - Flags();
        DrawLcd(handle, remaining, new UIBox2(m, 3 * s, m + 62 * s, 3 * s + h), s);

        var fs = 30 * s;
        var fr = UIBox2.FromDimensions(m + gridW / 2 - fs / 2, 3 * s + (h - fs) / 2, fs, fs);
        DrawBevel(handle, fr, s, true);
        DrawFace(handle, fr.Center, fs * 0.36f, CurrentFace, s);
    }

    private void DrawLcd(DrawingHandleScreen handle, int value, UIBox2 box, float s)
    {
        handle.DrawRect(box, Color.Black);
        var font = GetFont("/Fonts/RobotoMono/RobotoMono-Bold.ttf", 22);
        var text = (value < 0 ? "-" : "") + Math.Min(Math.Abs(value), 99).ToString(value < 0 ? "00" : "000");
        var dim = handle.GetDimensions(font, text, s);
        handle.DrawString(font, new Vector2(box.Left + (box.Width - dim.X) / 2, box.Top + (box.Height - dim.Y) / 2), text, s, Lcd);
    }

    private static void DrawBevel(DrawingHandleScreen handle, UIBox2 r, float s, bool raised)
    {
        var b = Math.Max(1f, 3 * s);
        handle.DrawRect(r, Covered);
        var light = raised ? CoveredLight : CoveredDark;
        var dark = raised ? CoveredDark : CoveredLight;
        handle.DrawRect(new UIBox2(r.Left, r.Top, r.Right, r.Top + b), light);
        handle.DrawRect(new UIBox2(r.Left, r.Top, r.Left + b, r.Bottom), light);
        handle.DrawRect(new UIBox2(r.Left, r.Bottom - b, r.Right, r.Bottom), dark);
        handle.DrawRect(new UIBox2(r.Right - b, r.Top, r.Right, r.Bottom), dark);
    }

    private void DrawFace(DrawingHandleScreen handle, Vector2 c, float r, Face face, float s)
    {
        handle.DrawCircle(c, r, FaceYellow);
        handle.DrawCircle(c, r, Color.Black, false);
        var eye = r * 0.14f;
        var ex = r * 0.38f;
        var ey = -r * 0.2f;
        switch (face)
        {
            case Face.Dead:
                foreach (var sx in Signs)
                {
                    var p = c + new Vector2(sx * ex, ey);
                    var d = r * 0.2f;
                    handle.DrawLine(p + new Vector2(-d, -d), p + new Vector2(d, d), Color.Black);
                    handle.DrawLine(p + new Vector2(-d, d), p + new Vector2(d, -d), Color.Black);
                }

                handle.DrawLine(c + new Vector2(-r * 0.4f, r * 0.55f), c + new Vector2(r * 0.4f, r * 0.55f), Color.Black);
                break;
            case Face.Cool:
                handle.DrawRect(UIBox2.FromDimensions(c.X - r * 0.75f, c.Y - r * 0.38f, r * 1.5f, r * 0.34f), Color.Black);
                handle.DrawLine(c + new Vector2(-r * 0.4f, r * 0.4f), c + new Vector2(0, r * 0.6f), Color.Black);
                handle.DrawLine(c + new Vector2(0, r * 0.6f), c + new Vector2(r * 0.4f, r * 0.4f), Color.Black);
                break;
            case Face.Oh:
                handle.DrawCircle(c + new Vector2(-ex, ey), eye * 1.2f, Color.Black);
                handle.DrawCircle(c + new Vector2(ex, ey), eye * 1.2f, Color.Black);
                handle.DrawCircle(c + new Vector2(0, r * 0.5f), r * 0.2f, Color.Black, false);
                break;
            default:
                handle.DrawCircle(c + new Vector2(-ex, ey), eye * 1.2f, Color.Black);
                handle.DrawCircle(c + new Vector2(ex, ey), eye * 1.2f, Color.Black);
                handle.DrawLine(c + new Vector2(-r * 0.45f, r * 0.35f), c + new Vector2(-r * 0.2f, r * 0.58f), Color.Black);
                handle.DrawLine(c + new Vector2(-r * 0.2f, r * 0.58f), c + new Vector2(r * 0.2f, r * 0.58f), Color.Black);
                handle.DrawLine(c + new Vector2(r * 0.2f, r * 0.58f), c + new Vector2(r * 0.45f, r * 0.35f), Color.Black);
                break;
        }
    }

    private void DrawCell(DrawingHandleScreen handle, int x, int y, UIBox2 r, float s, float? lossElapsed)
    {
        var i = y * _size + x;
        var v = _cells[i];

        // Loss animation: a mine looks as before the hit until it explodes, then shows on a scorched cell.
        if (lossElapsed is { } t && i < _explodeAt.Length && _explodeAt[i] >= 0)
        {
            if (t < _explodeAt[i])
            {
                DrawBevel(handle, r, s, true);
                if (v == MinesweeperPuzzle.CellFlag)
                    DrawFlag(handle, r, s);
                return;
            }

            handle.DrawRect(r, v == MinesweeperPuzzle.CellHitMine ? new Color(0.55f, 0.05f, 0.05f) : Scorched);
            handle.DrawRect(new UIBox2(r.Left, r.Top, r.Right, r.Top + 1), GridLine);
            handle.DrawRect(new UIBox2(r.Left, r.Top, r.Left + 1, r.Bottom), GridLine);
            DrawMine(handle, r.Center, r.Width * 0.27f, s);
            return;
        }

        if (v <= 8 || v == MinesweeperPuzzle.CellMine || v == MinesweeperPuzzle.CellHitMine)
        {
            handle.DrawRect(r, v == MinesweeperPuzzle.CellHitMine ? new Color(0.55f, 0.05f, 0.05f) : Open);
            handle.DrawRect(new UIBox2(r.Left, r.Top, r.Right, r.Top + 1), GridLine);
            handle.DrawRect(new UIBox2(r.Left, r.Top, r.Left + 1, r.Bottom), GridLine);

            if (v > 8)
            {
                DrawMine(handle, r.Center, r.Width * 0.27f, s);
                return;
            }

            if (v > 0)
            {
                var font = GetFont("/Fonts/NotoSans/NotoSans-Bold.ttf", (int) (r.Width / s * 0.5f));
                var text = v.ToString();
                var dim = handle.GetDimensions(font, text, s);
                handle.DrawString(font, new Vector2(r.Left + (r.Width - dim.X) / 2, r.Top + (r.Height - dim.Y) / 2), text, s, NumberColors[v]);
            }

            return;
        }

        DrawBevel(handle, r, s, true);
        if (v == MinesweeperPuzzle.CellFlag || v == MinesweeperPuzzle.CellWrongFlag)
        {
            DrawFlag(handle, r, s);
            if (v == MinesweeperPuzzle.CellWrongFlag)
            {
                var d = r.Width * 0.3f;
                handle.DrawLine(r.Center + new Vector2(-d, -d), r.Center + new Vector2(d, d), Color.Red);
                handle.DrawLine(r.Center + new Vector2(-d, d), r.Center + new Vector2(d, -d), Color.Red);
            }
        }
        else if (v == MinesweeperPuzzle.CellQuestion)
        {
            var font = GetFont("/Fonts/NotoSans/NotoSans-Bold.ttf", (int) (r.Width / s * 0.55f));
            var dim = handle.GetDimensions(font, "?", s);
            handle.DrawString(font, new Vector2(r.Left + (r.Width - dim.X) / 2, r.Top + (r.Height - dim.Y) / 2), "?", s, Color.FromHex("#ffd83a"));
        }
    }

    private static void DrawFlag(DrawingHandleScreen handle, UIBox2 r, float s)
    {
        var w = r.Width;
        var poleX = r.Left + w * 0.52f;
        handle.DrawRect(new UIBox2(poleX - s, r.Top + w * 0.2f, poleX + s, r.Top + w * 0.78f), Color.Black);
        handle.DrawRect(new UIBox2(r.Left + w * 0.32f, r.Top + w * 0.74f, r.Left + w * 0.72f, r.Top + w * 0.82f), Color.Black);
        FlagTri[0] = new Vector2(poleX, r.Top + w * 0.2f);
        FlagTri[1] = new Vector2(r.Left + w * 0.22f, r.Top + w * 0.36f);
        FlagTri[2] = new Vector2(poleX, r.Top + w * 0.52f);
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, FlagTri, FlagRed);
    }

    private static void DrawMine(DrawingHandleScreen handle, Vector2 c, float r, float s)
    {
        for (var k = 0; k < 4; k++)
        {
            var a = k * MathF.PI / 4;
            var d = new Vector2(MathF.Cos(a), MathF.Sin(a)) * r * 1.5f;
            handle.DrawLine(c - d, c + d, MineDark.WithRed(0.55f));
        }

        handle.DrawCircle(c, r, MineDark.WithRed(0.55f));
        handle.DrawCircle(c + new Vector2(-r * 0.3f, -r * 0.3f), r * 0.28f, Color.White);
    }
}
