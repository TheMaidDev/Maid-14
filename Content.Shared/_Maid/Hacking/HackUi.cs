using Robust.Shared.Serialization;

namespace Content.Shared._Maid.Hacking;

[Serializable, NetSerializable]
public enum HackUiKey : byte
{
    Key,
}

/// <summary>Server -> client. If <see cref="LockedOut"/> the client shows a black screen with "access restricted".</summary>
[Serializable, NetSerializable]
public sealed class HackBuiState : BoundUserInterfaceState
{
    public int Size;
    public byte[] Types;
    public byte[] Rotations;
    /// <summary>Server <c>IGameTiming.CurTime</c> at which the attempt expires.</summary>
    public TimeSpan EndTime;
    public bool LockedOut;
    public HackGame Game;
    /// <summary>
    /// Minesweeper only: the shared board (<see cref="Size"/> is the board side).
    /// <see cref="Cells"/> uses the encoding of <see cref="MinesweeperPuzzle"/>; <see cref="Lost"/> means a mine was hit.
    /// </summary>
    public int Mines;
    public byte[] Cells = Array.Empty<byte>();
    public bool Lost;
    /// <summary>
    /// The entity ran out of attempts (<see cref="HackableComponent.RetryCount"/>); implies <see cref="LockedOut"/>.
    /// The lock panel says so, and no new attempt can be started from the window.
    /// </summary>
    public bool HackLocked;

    public HackBuiState(int size, byte[] types, byte[] rotations, TimeSpan endTime, bool lockedOut,
        HackGame game = HackGame.Pipes, int mines = 0, byte[]? cells = null, bool lost = false, bool hackLocked = false)
    {
        HackLocked = hackLocked;
        Game = game;
        Mines = mines;
        Cells = cells ?? Array.Empty<byte>();
        Lost = lost;
        Size = size;
        Types = types;
        Rotations = rotations;
        EndTime = endTime;
        LockedOut = lockedOut;
    }
}

/// <summary>
/// Client -> server: rotate one tile. The puzzle is shared per entity and the server owns the rotations;
/// the server checks for completion after every rotation and pushes the new state to all viewers.
/// </summary>
[Serializable, NetSerializable]
public sealed class HackRotateMessage : BoundUserInterfaceMessage
{
    public int Index;
    public bool Clockwise;

    public HackRotateMessage(int index, bool clockwise)
    {
        Index = index;
        Clockwise = clockwise;
    }
}

/// <summary>
/// Client -> server (minesweeper): one move on the shared board.
/// <see cref="Action"/> is one of <see cref="MinesweeperPuzzle.ActionReveal"/>, <see cref="MinesweeperPuzzle.ActionMark"/>,
/// <see cref="MinesweeperPuzzle.ActionChord"/>.
/// </summary>
[Serializable, NetSerializable]
public sealed class HackMinesweeperActionMessage : BoundUserInterfaceMessage
{
    public int X;
    public int Y;
    public byte Action;

    public HackMinesweeperActionMessage(int x, int y, byte action)
    {
        X = x;
        Y = y;
        Action = action;
    }
}

/// <summary>DoAfter of an I.C.E. Breaker used on a hackable entity (see <see cref="IceBreakerComponent"/>).</summary>
[Serializable, NetSerializable]
public sealed partial class IceBreakerDoAfterEvent : Content.Shared.DoAfter.SimpleDoAfterEvent
{
}

/// <summary>DoAfter fired before the hack UI opens (see <see cref="HackableComponent.DoAfterDelay"/>).</summary>
[Serializable, NetSerializable]
public sealed partial class HackDoAfterEvent : Content.Shared.DoAfter.SimpleDoAfterEvent
{
}
