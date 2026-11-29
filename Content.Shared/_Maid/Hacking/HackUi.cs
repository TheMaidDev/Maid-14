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
    /// <summary>Minesweeper only: board seed and mine count (<see cref="Size"/> is the board side).</summary>
    public int Seed;
    public int Mines;

    public HackBuiState(int size, byte[] types, byte[] rotations, TimeSpan endTime, bool lockedOut,
        HackGame game = HackGame.Pipes, int seed = 0, int mines = 0)
    {
        Game = game;
        Seed = seed;
        Mines = mines;
        Size = size;
        Types = types;
        Rotations = rotations;
        EndTime = endTime;
        LockedOut = lockedOut;
    }
}

/// <summary>Client -> server: current rotations; server verifies with <see cref="PipePuzzle.IsSolved"/>.</summary>
[Serializable, NetSerializable]
public sealed class HackSubmitMessage : BoundUserInterfaceMessage
{
    public byte[] Rotations;

    public HackSubmitMessage(byte[] rotations)
    {
        Rotations = rotations;
    }
}

/// <summary>Client -> server (minesweeper): first clicked cell and the revealed cells of a won board.</summary>
[Serializable, NetSerializable]
public sealed class HackMinesweeperSubmitMessage : BoundUserInterfaceMessage
{
    public int FirstX;
    public int FirstY;
    public bool[] Revealed;

    public HackMinesweeperSubmitMessage(int firstX, int firstY, bool[] revealed)
    {
        FirstX = firstX;
        FirstY = firstY;
        Revealed = revealed;
    }
}

/// <summary>Client -> server (minesweeper): player stepped on a mine; the server locks the attempt out.</summary>
[Serializable, NetSerializable]
public sealed class HackMineHitMessage : BoundUserInterfaceMessage
{
    public int FirstX;
    public int FirstY;
    public int X;
    public int Y;

    public HackMineHitMessage(int firstX, int firstY, int x, int y)
    {
        FirstX = firstX;
        FirstY = firstY;
        X = x;
        Y = y;
    }
}

/// <summary>DoAfter fired before the hack UI opens (see <see cref="HackableComponent.DoAfterDelay"/>).</summary>
[Serializable, NetSerializable]
public sealed partial class HackDoAfterEvent : Content.Shared.DoAfter.SimpleDoAfterEvent
{
}
