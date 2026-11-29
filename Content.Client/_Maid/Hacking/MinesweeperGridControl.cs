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
/// </summary>
public sealed class MinesweeperGridControl : Control
{
    [Dependency] private readonly IResourceCache _cache = default!;

    public enum Face : byte { Smile, Oh, Dead, Cool }

    private const float HeaderH = 40f;
    private const float BoardPad = 6f;
    private const float LoseDelay = 1.4f;

    private static readonly Color Covered = new(0.42f, 0.46f, 0.52f);
    private static readonly Color CoveredLight = new(0.66f, 0.71f, 0.78f);
    private static readonly Color CoveredDark = new(0.2f, 0.23f, 0.27f);
    private static readonly Color Open = new(0.09f, 0.11f, 0.14f);
    private static readonly Color GridLine = new(0.04f, 0.05f, 0.06f);
    private static readonly Color FlagRed = Color.FromHex("#e02020");
    private static readonly Color MineDark = Color.FromHex("#101010");
    private static readonly Color Lcd = Color.FromHex("#ff2a1a");
    private static readonly Color FaceYellow = Color.FromHex("#ffd83a");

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
    private int _seed;
    private bool[]? _mines;
    private bool[] _revealed = Array.Empty<bool>();
    private byte[] _marks = Array.Empty<byte>(); // 0 none, 1 flag, 2 question
    private int _firstX = -1;
    private int _firstY = -1;
    private bool _won;
    private bool _lost;
    private int _hitX;
    private int _hitY;
    private float _loseTimer;
    private bool _loseSent;
    private bool _pressing;

    private byte[] _numbers = Array.Empty<byte>();
    private readonly Dictionary<(string, int), VectorFont> _fonts = new();
    private static readonly Vector2[] FlagTri = new Vector2[3];
    private static readonly float[] Signs = { -1f, 1f };

    public bool Interactive = true;

    /// <summary>True while the lost board is being shown, before the window may lock.</summary>
    public bool LoseAnimating => _lost && _loseTimer > 0;

    /// <summary>Raised when the lose animation is over.</summary>
    public event Action? LoseFinished;

    /// <summary>Won board: first click and revealed cells.</summary>
    public event Action<int, int, bool[]>? Won;

    /// <summary>Mine hit: first click and the mine cell.</summary>
    public event Action<int, int, int, int>? MineHit;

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

    public void SetPuzzle(int size, int mines, int seed)
    {
        // The server re-pushes state (e.g. on reopen); keep the running game if it is the same board.
        if (size == _size && mines == _mineCount && seed == _seed && _revealed.Length == size * size)
            return;

        _size = size;
        _mineCount = mines;
        _seed = seed;
        _mines = null;
        _numbers = Array.Empty<byte>();
        _revealed = new bool[size * size];
        _marks = new byte[size * size];
        _firstX = _firstY = -1;
        _won = _lost = _loseSent = _pressing = false;
        _loseTimer = 0;

        var cell = CellFor(size);
        MinSize = new Vector2(size * cell + BoardPad * 2, size * cell + HeaderH + BoardPad * 2);
    }

    private VectorFont GetFont(string path, int size)
    {
        if (!_fonts.TryGetValue((path, size), out var font))
            _fonts[(path, size)] = font = new VectorFont(_cache.GetResource<FontResource>(path), size);
        return font;
    }

    private int Flags()
    {
        var c = 0;
        foreach (var m in _marks)
        {
            if (m == 1)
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

    private void Reveal(int x, int y)
    {
        var i = y * _size + x;
        if (_revealed[i] || _marks[i] == 1)
            return;

        if (_mines == null)
        {
            _firstX = x;
            _firstY = y;
            _mines = MinesweeperPuzzle.Generate(_size, _mineCount, _seed, x, y);
            _numbers = new byte[_mines.Length];
            for (var k = 0; k < _numbers.Length; k++)
                _numbers[k] = (byte) MinesweeperPuzzle.Neighbours(_size, _mines, k % _size, k / _size);
        }

        var flagged = new bool[_marks.Length];
        for (var k = 0; k < flagged.Length; k++)
            flagged[k] = _marks[k] == 1;

        if (MinesweeperPuzzle.Reveal(_size, _mines, _revealed, flagged, x, y))
        {
            Lose(x, y);
            return;
        }

        CheckWin();
    }

    /// <summary>Open all neighbours of a revealed number whose flag count matches it.</summary>
    private void Chord(int x, int y)
    {
        if (_mines == null)
            return;
        var i = y * _size + x;
        if (!_revealed[i])
            return;
        int number = _numbers[i];
        if (number == 0)
            return;

        var flags = 0;
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var nx = x + dx;
            var ny = y + dy;
            if ((dx != 0 || dy != 0) && nx >= 0 && ny >= 0 && nx < _size && ny < _size && _marks[ny * _size + nx] == 1)
                flags++;
        }

        if (flags != number)
            return;

        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var nx = x + dx;
            var ny = y + dy;
            if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= _size || ny >= _size)
                continue;
            Reveal(nx, ny);
            if (_lost)
                return;
        }
    }

    private void Lose(int x, int y)
    {
        _lost = true;
        _hitX = x;
        _hitY = y;
        _loseTimer = LoseDelay;
        // Tell the server right away so closing the window cannot dodge the lockout.
        MineHit?.Invoke(_firstX, _firstY, x, y);
    }

    private void CheckWin()
    {
        if (_mines == null || !MinesweeperPuzzle.IsSolved(_size, _mines, _revealed))
            return;
        _won = true;
        // Auto-flag remaining mines like the classic game.
        for (var i = 0; i < _mines.Length; i++)
        {
            if (_mines[i])
                _marks[i] = 1;
        }

        Won?.Invoke(_firstX, _firstY, (bool[]) _revealed.Clone());
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (!Interactive || _size <= 0 || _won || _lost)
            return;

        var left = args.Function == EngineKeyFunctions.UIClick;
        var right = args.Function == EngineKeyFunctions.UIRightClick;
        var middle = args.Function == ContentKeyFunctions.MouseMiddle;
        if (!left && !right && !middle)
            return;

        if (!TryCell(args.RelativePixelPosition, out var x, out var y))
            return;

        args.Handle();
        var i = y * _size + x;

        if (right)
        {
            if (!_revealed[i])
                _marks[i] = (byte) ((_marks[i] + 1) % 3);
            return;
        }

        _pressing = true;
        if (middle || (left && _revealed[i]))
            Chord(x, y);
        else if (left)
            Reveal(x, y);
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        _pressing = false;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (!_lost || _loseSent)
            return;

        _loseTimer -= args.DeltaSeconds;
        if (_loseTimer > 0)
            return;

        _loseSent = true;
        LoseFinished?.Invoke();
    }

    private Face CurrentFace => _lost ? Face.Dead : _won ? Face.Cool : _pressing ? Face.Oh : Face.Smile;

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

        for (var y = 0; y < _size; y++)
        {
            for (var x = 0; x < _size; x++)
                DrawCell(handle, x, y, UIBox2.FromDimensions(m + x * cell, top + y * cell, cell, cell), s);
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

    private void DrawCell(DrawingHandleScreen handle, int x, int y, UIBox2 r, float s)
    {
        var i = y * _size + x;
        var showMine = _mines != null && _mines[i] && _lost;

        if (_revealed[i] || (showMine && _marks[i] != 1))
        {
            handle.DrawRect(r, (_lost && x == _hitX && y == _hitY) ? new Color(0.55f, 0.05f, 0.05f) : Open);
            handle.DrawRect(new UIBox2(r.Left, r.Top, r.Right, r.Top + 1), GridLine);
            handle.DrawRect(new UIBox2(r.Left, r.Top, r.Left + 1, r.Bottom), GridLine);

            if (_mines != null && _mines[i])
            {
                DrawMine(handle, r.Center, r.Width * 0.27f, s);
                return;
            }

            int n = _mines == null ? 0 : _numbers[i];
            if (n > 0)
            {
                var font = GetFont("/Fonts/NotoSans/NotoSans-Bold.ttf", (int) (r.Width / s * 0.5f));
                var text = n.ToString();
                var dim = handle.GetDimensions(font, text, s);
                handle.DrawString(font, new Vector2(r.Left + (r.Width - dim.X) / 2, r.Top + (r.Height - dim.Y) / 2), text, s, NumberColors[n]);
            }

            return;
        }

        DrawBevel(handle, r, s, true);
        var mark = _marks[i];
        if (mark == 1)
        {
            DrawFlag(handle, r, s);
            if (_lost && _mines != null && !_mines[i])
            {
                // Wrong flag: red cross.
                var d = r.Width * 0.3f;
                handle.DrawLine(r.Center + new Vector2(-d, -d), r.Center + new Vector2(d, d), Color.Red);
                handle.DrawLine(r.Center + new Vector2(-d, d), r.Center + new Vector2(d, -d), Color.Red);
            }
        }
        else if (mark == 2)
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
