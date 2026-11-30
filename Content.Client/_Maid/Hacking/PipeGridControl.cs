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

/// <summary>
/// Draws and handles clicks on the N x N pipe puzzle grid.
/// Client prediction: a click rotates the tile at once and is kept as a pending move (sequence number, tile, delta).
/// Every server state replaces the base rotations; pending moves the server has acknowledged for this player
/// (<see cref="HackBuiState.RotateAcks"/>) are dropped and the rest are re-applied on top, so a push that predates
/// the latest clicks never turns tiles back. A new board (attempt) drops all pending moves.
/// </summary>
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
    private byte[] _serverRotations = Array.Empty<byte>();
    private bool[] _connected = Array.Empty<bool>();
    private PipeEnds _ends;
    private int _attempt = -1;

    // Sequence numbers are unique per client process, so a reopened window never reuses an acknowledged number.
    private static int _nextSeq;
    private readonly List<(int Seq, int Index, byte Delta)> _pending = new();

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

    /// <summary>
    /// Raised with (tile index, clockwise, sequence number, attempt) when the player rotates a tile; the server owns the state.
    /// </summary>
    public event Action<int, bool, int, int>? Rotated;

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

    /// <summary>Pixel size (unscaled) the control needs for a board of <paramref name="size"/>.</summary>
    public static Vector2 SizeFor(int size)
    {
        var side = size * CellFor(size) + Pad * 2;
        return new Vector2(side, side);
    }

    /// <param name="ack">Last of this player's moves the server has applied (-1 if none).</param>
    /// <param name="final">Solved/final board: show the server rotations as they are and drop pending moves.</param>
    public void SetPuzzle(int size, byte[] types, byte[] rotations, PipeEnds ends, int attempt, int ack, bool final = false)
    {
        // A malformed state (arrays not matching the size, ends off the border) is drawn as an empty board.
        if (size < 0 || types.Length != size * size || rotations.Length != size * size || (size > 0 && !ends.IsValid(size)))
            size = 0;

        if (attempt != _attempt || size != _size || final)
            _pending.Clear();
        else
            _pending.RemoveAll(p => p.Seq <= ack);

        _attempt = attempt;
        _size = size;
        _ends = ends;
        _types = (byte[]) types.Clone();
        _serverRotations = (byte[]) rotations.Clone();
        ApplyPending();

        // Deterministic per-puzzle colours (stable across repeated state pushes).
        var seed = 17;
        foreach (var t in types)
            seed = unchecked(seed * 31 + t);
        var rng = new Random(seed);
        _tileColors = new Color[types.Length];
        for (var i = 0; i < _tileColors.Length; i++)
            _tileColors[i] = Palette[rng.Next(Palette.Length)];

        MinSize = SizeFor(size);
    }

    /// <summary>Displayed rotations = server rotations + not yet acknowledged local moves.</summary>
    private void ApplyPending()
    {
        _rotations = (byte[]) _serverRotations.Clone();
        foreach (var (_, index, delta) in _pending)
        {
            if (index >= 0 && index < _rotations.Length)
                _rotations[index] = (byte) ((_rotations[index] + delta) & 3);
        }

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
        _sinkOk = PipePuzzle.Flood(n, _types, _rotations, _ends, n > 0 ? _connected : null, out _sourceOk);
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
        var pos = args.RelativePixelPosition - new Vector2(Pad * UIScale, Pad * UIScale);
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

        // Predicted local rotation, kept until the server acknowledges it (see class summary).
        var seq = ++_nextSeq;
        _pending.Add((seq, i, (byte) delta));
        _rotations[i] = (byte) ((_rotations[i] + delta) & 3);
        args.Handle();
        Recompute();
        Rotated?.Invoke(i, delta == 1, seq, _attempt);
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
                var rect = UIBox2.FromDimensions(pad + x * cell, pad + y * cell, cell, cell);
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
            handle.DrawRect(new UIBox2(pad + k * cell - line / 2, pad, pad + k * cell + line / 2, pad + gridPx), GridLine);
            handle.DrawRect(new UIBox2(pad, pad + k * cell - line / 2, pad + gridPx, pad + k * cell + line / 2), GridLine);
        }

        // Source A points into the grid at its border cell, sink B points out of its border cell.
        DrawEndpoint(handle, "A", _ends.Source, _ends.SourceSide, true, _sourceOk ? Color.LimeGreen : Color.Orange, cell, pad, scale);
        DrawEndpoint(handle, "B", _ends.Sink, _ends.SinkSide, false, _sinkOk ? Color.LimeGreen : Color.Cyan, cell, pad, scale);
    }

    // Reused vertex buffers: stackalloc is not allowed by the sandbox IL checker.
    private readonly Vector2[] _shaftVerts = new Vector2[6];
    private readonly Vector2[] _headVerts = new Vector2[3];

    private void DrawEndpoint(DrawingHandleScreen handle, string label, int index, byte side, bool inward, Color color,
        float cell, float pad, float scale)
    {
        // Outward unit vector of the side, and the midpoint of that cell edge.
        var dir = side switch
        {
            PipePuzzle.N => new Vector2(0, -1),
            PipePuzzle.S => new Vector2(0, 1),
            PipePuzzle.W => new Vector2(-1, 0),
            _ => new Vector2(1, 0),
        };
        var x = index % _size;
        var y = index / _size;
        var center = new Vector2(pad + (x + 0.5f) * cell, pad + (y + 0.5f) * cell);
        var edge = center + dir * (cell / 2);
        var normal = new Vector2(-dir.Y, dir.X);

        // Shaft across the padding strip, arrow head at the grid edge (A, pointing in) or at the outer end (B, pointing out).
        var len = pad * 0.6f;
        var outer = edge + dir * len;
        var h = 1.5f * scale;
        var a = edge + normal * h;
        var b = edge - normal * h;
        var c = outer - normal * h;
        var d = outer + normal * h;
        var shaft = _shaftVerts;
        shaft[0] = a; shaft[1] = b; shaft[2] = c; shaft[3] = a; shaft[4] = c; shaft[5] = d;
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, shaft, color);

        var tip = inward ? edge : outer;
        var back = tip + (inward ? dir : -dir) * 7f * scale;
        var w = 5f * scale;
        var head = _headVerts;
        head[0] = tip; head[1] = back + normal * w; head[2] = back - normal * w;
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, head, color);

        // Label beside the shaft, offset along the edge so it does not cover the arrow.
        _font ??= new VectorFont(_cache.GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Bold.ttf"), 12);
        var dim = handle.GetDimensions(_font, label, scale);
        var mid = edge + dir * (len * 0.55f) + normal * (w + 2f * scale + Math.Max(dim.X, dim.Y) / 2);
        handle.DrawString(_font, mid - dim / 2, label, scale, color);
    }
}
