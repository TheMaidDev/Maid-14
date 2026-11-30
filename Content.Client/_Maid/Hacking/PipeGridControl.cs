using System.Numerics;
using Robust.Shared.GameObjects;
using Content.Shared._Maid.Hacking;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Utility;
using Robust.Client.GameObjects;
using Robust.Shared.IoC;

namespace Content.Client._Maid.Hacking;

/// <summary>Draws and handles clicks on the N x N pipe puzzle grid.</summary>
public sealed class PipeGridControl : Control
{
    [Dependency] private readonly IEntitySystemManager _sysMan = default!;
    [Dependency] private readonly IResourceCache _cache = default!;

    private const float Pad = 26f;
    private static readonly string RsiPath = "/Textures/Structures/Piping/Atmospherics/pipe.rsi";

    private static readonly Color CellBg = new(0.08f, 0.1f, 0.12f);
    private static readonly Color EmptyBg = new(0.04f, 0.04f, 0.05f);
    private static readonly Color GridLine = new(0.25f, 0.28f, 0.32f);

    private readonly Texture?[] _textures = new Texture?[5];
    // Quarter-turns clockwise to add so the art matches PipePuzzle base masks
    // (Straight=N|S, Bend=N|E, T=N|E|W, Cross=all).
    // Art: straight is N|S (0), bend is W|S (2), T is E|W|S (2), cross symmetric.
    private static readonly int[] ArtOffset = { 0, 0, 2, 2, 0 };

    private int _size;
    private byte[] _types = Array.Empty<byte>();
    private byte[] _rotations = Array.Empty<byte>();
    private bool[] _connected = Array.Empty<bool>();

    // Standard station pipe colours (spray painter palette + atmos pipe colours).
    private static readonly Color[] Palette =
    {
        Color.FromHex("#990000"), // waste
        Color.FromHex("#0055cc"), // distro
        Color.FromHex("#03fcd3"), // air
        Color.FromHex("#947507"), // mix
        Color.FromHex("#FF1212"), // red
        Color.FromHex("#B3A234"), // yellow
        Color.FromHex("#3AB334"), // green
        Color.FromHex("#0335FC"), // blue
        Color.FromHex("#FFFFFF"), // white
    };

    private Color[] _tileColors = Array.Empty<Color>();
    private bool _sourceOk;
    private bool _sinkOk;
    private VectorFont? _font;

    public bool Interactive = true;

    /// <summary>Raised once when the puzzle becomes solved by the player.</summary>
    /// <summary>Raised with (tile index, clockwise) when the player rotates a tile; the server owns the state.</summary>
    public event Action<int, bool>? Rotated;

    public PipeGridControl()
    {
        IoCManager.InjectDependencies(this);
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
    }

    private static float CellFor(int size) => size switch
    {
        <= 6 => 64f,
        <= 10 => 44f,
        _ => 32f,
    };

    public void SetPuzzle(int size, byte[] types, byte[] rotations)
    {
        // The puzzle is shared and server-authoritative: always take the server rotations.
        // A malformed state (arrays not matching the size) is drawn as an empty board instead of throwing.
        if (size < 0 || types.Length != size * size || rotations.Length != size * size)
            size = 0;

        _size = size;
        _types = (byte[]) types.Clone();
        _rotations = (byte[]) rotations.Clone();

        // Deterministic per-puzzle colours (stable across repeated state pushes).
        var seed = 17;
        foreach (var t in types)
            seed = unchecked(seed * 31 + t);
        var rng = new Random(seed);
        _tileColors = new Color[types.Length];
        for (var i = 0; i < _tileColors.Length; i++)
            _tileColors[i] = Palette[rng.Next(Palette.Length)];

        var cell = CellFor(size);
        MinSize = new Vector2(size * cell + Pad * 2, size * cell);
        Recompute();
    }

    private Texture? GetTex(byte type)
    {
        if (type == 0 || type >= _textures.Length)
            return null;
        if (_textures[type] != null)
            return _textures[type];

        var state = type switch
        {
            PipePuzzle.TypeStraight => "storageStraight",
            PipePuzzle.TypeBend => "storageBend",
            PipePuzzle.TypeT => "storageTJunction",
            _ => "storageFourway",
        };
        var sprites = _sysMan.GetEntitySystem<SpriteSystem>();
        return _textures[type] = sprites.Frame0(new SpriteSpecifier.Rsi(new ResPath(RsiPath), state));
    }

    private void Recompute()
    {
        var n = _size;
        _connected = new bool[n * n];
        _sourceOk = false;
        _sinkOk = false;
        if (n <= 0 || _types.Length != n * n || _rotations.Length != n * n)
            return;

        if ((PipePuzzle.Mask(_types[0], _rotations[0]) & PipePuzzle.W) == 0)
            return;
        _sourceOk = true;

        var stack = new Stack<int>();
        stack.Push(0);
        _connected[0] = true;
        while (stack.Count > 0)
        {
            var i = stack.Pop();
            var m = PipePuzzle.Mask(_types[i], _rotations[i]);
            var x = i % n;
            var y = i / n;
            if (i == n * n - 1 && (m & PipePuzzle.E) != 0)
                _sinkOk = true;

            TryStep(m, PipePuzzle.N, PipePuzzle.S, x, y - 1, stack);
            TryStep(m, PipePuzzle.E, PipePuzzle.W, x + 1, y, stack);
            TryStep(m, PipePuzzle.S, PipePuzzle.N, x, y + 1, stack);
            TryStep(m, PipePuzzle.W, PipePuzzle.E, x - 1, y, stack);
        }
    }

    private void TryStep(byte mask, byte dir, byte opposite, int nx, int ny, Stack<int> stack)
    {
        if ((mask & dir) == 0 || nx < 0 || ny < 0 || nx >= _size || ny >= _size)
            return;
        var ni = ny * _size + nx;
        if (_connected[ni])
            return;
        if ((PipePuzzle.Mask(_types[ni], _rotations[ni]) & opposite) == 0)
            return;
        _connected[ni] = true;
        stack.Push(ni);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (!Interactive || _size <= 0)
            return;

        int delta;
        if (args.Function == EngineKeyFunctions.UIClick)
            delta = 1;
        else if (args.Function == EngineKeyFunctions.UIRightClick)
            delta = 3;
        else
            return;

        var cell = CellFor(_size) * UIScale;
        var pos = args.RelativePixelPosition - new Vector2(Pad * UIScale, 0);
        if (pos.X < 0 || pos.Y < 0)
            return;
        var x = (int) (pos.X / cell);
        var y = (int) (pos.Y / cell);
        if (x >= _size || y >= _size)
            return;

        var i = y * _size + x;
        if (_types[i] == PipePuzzle.TypeEmpty)
        {
            args.Handle();
            return;
        }

        // Optimistic local rotation; the server state overwrites it.
        _rotations[i] = (byte) ((_rotations[i] + delta) & 3);
        args.Handle();
        Recompute();
        Rotated?.Invoke(i, delta == 1);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (_size <= 0)
            return;

        var scale = UIScale;
        var cell = CellFor(_size) * scale;
        var pad = Pad * scale;
        var gridPx = cell * _size;
        var line = Math.Max(1f, scale);

        for (var y = 0; y < _size; y++)
        {
            for (var x = 0; x < _size; x++)
            {
                var i = y * _size + x;
                var type = _types[i];
                var rect = UIBox2.FromDimensions(pad + x * cell, y * cell, cell, cell);
                handle.DrawRect(rect, type == PipePuzzle.TypeEmpty ? EmptyBg : CellBg);

                var tex = GetTex(type);
                if (tex == null)
                    continue;

                var inset = cell * 0.04f;
                var art = new UIBox2(rect.Left + inset, rect.Top + inset, rect.Right - inset, rect.Bottom - inset);
                var turns = (_rotations[i] + ArtOffset[type]) & 3;
                var orig = handle.GetTransform();
                if (turns != 0)
                {
                    var rot = Matrix3x2.CreateRotation((float) (turns * Math.PI / 2), rect.Center);
                    handle.SetTransform(Matrix3x2.Multiply(rot, orig));
                }

                handle.DrawTextureRect(tex, art, _connected[i] ? _tileColors[i] : _tileColors[i] * new Color(0.7f, 0.7f, 0.7f));
                handle.SetTransform(orig);
            }
        }

        // Grid lines.
        for (var k = 0; k <= _size; k++)
        {
            handle.DrawRect(new UIBox2(pad + k * cell - line / 2, 0, pad + k * cell + line / 2, gridPx), GridLine);
            handle.DrawRect(new UIBox2(pad, k * cell - line / 2, pad + gridPx, k * cell + line / 2), GridLine);
        }

        // Source A (left of cell 0,0) and sink B (right of last cell).
        DrawEndpoint(handle, "A", new Vector2(pad, cell / 2), -1, _sourceOk ? Color.LimeGreen : Color.Orange, pad, scale);
        DrawEndpoint(handle, "B", new Vector2(pad + gridPx, gridPx - cell / 2), 1, _sinkOk ? Color.LimeGreen : Color.Cyan, pad, scale);
    }

    private void DrawEndpoint(DrawingHandleScreen handle, string label, Vector2 edge, int side, Color color, float pad, float scale)
    {
        // Arrow pointing into the grid for A (side -1) or out of it for B (side +1), as a small bar plus label.
        var h = 3f * scale;
        var len = pad * 0.45f;
        var x0 = side < 0 ? edge.X - len : edge.X;
        handle.DrawRect(new UIBox2(x0, edge.Y - h / 2, x0 + len, edge.Y + h / 2), color);
        // Arrow head: stack of shrinking bars pointing right.
        var headX = side < 0 ? edge.X - len * 0.35f : edge.X + len;
        for (var s = 0; s < 4; s++)
        {
            var half = (4 - s) * 1.2f * scale;
            var hx = headX + s * 1.2f * scale - (side < 0 ? 0 : 3f * scale);
            handle.DrawRect(new UIBox2(hx, edge.Y - half, hx + 1.2f * scale, edge.Y + half), color);
        }

        _font ??= new VectorFont(_cache.GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Bold.ttf"), 12);
        var font = _font;
        var dim = handle.GetDimensions(font, label, scale);
        var tx = side < 0 ? edge.X - pad + 2 * scale : edge.X + pad - dim.X - 2 * scale;
        handle.DrawString(font, new Vector2(tx, edge.Y - dim.Y / 2 - h * 3), label, scale, color);
    }
}
