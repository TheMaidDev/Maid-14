using Robust.Shared.Serialization;
using Robust.Shared.GameObjects;

namespace Content.Shared._Maid.MiniGames;

[Serializable, NetSerializable]
public enum MiniGameUiKey : byte
{
    Key,
}

/// <summary>Server -> client. If <see cref="LockedOut"/> the client shows a black screen with "access restricted".</summary>
[Serializable, NetSerializable]
public sealed class MiniGameBuiState : BoundUserInterfaceState
{
    public int Size;
    public byte[] Types;
    public byte[] Rotations;
    /// <summary>Server <c>IGameTiming.CurTime</c> at which the attempt expires.</summary>
    public TimeSpan EndTime;
    public bool LockedOut;
    public MiniGameType Game;
    /// <summary>Window colour scheme, from <see cref="MiniGameComponent.Style"/> (static per entity).</summary>
    public MiniGameStyle Style;
    /// <summary>
    /// Minesweeper only: the shared board (<see cref="Size"/> is the board side).
    /// <see cref="Cells"/> uses the encoding of <see cref="MinesweeperPuzzle"/>; <see cref="Lost"/> means a mine was hit.
    /// </summary>
    public int Mines;
    public byte[] Cells = Array.Empty<byte>();
    public bool Lost;
    /// <summary>
    /// The entity ran out of attempts (<see cref="MiniGameComponent.RetryCount"/>); implies <see cref="LockedOut"/>.
    /// The lock panel says so, and no new attempt can be started from the window.
    /// </summary>
    public bool RetriesExhausted;

    /// <summary>
    /// The game was won (solved, or forced by something like an I.C.E. Breaker). The board fields hold the final board (or are empty);
    /// the window shows the success overlay on top of it, blocks input and closes itself after
    /// <see cref="SuccessDisplayTime"/>. The server closes the UI after the same delay as a backstop.
    /// </summary>
    public bool Solved;

    /// <summary>
    /// Minesweeper, <see cref="Lost"/> only: server time of the mine hit. Windows play the explosion sequence from then
    /// on and show the lock panel <see cref="LossDisplayTime"/> later.
    /// </summary>
    public TimeSpan LossStart;

    /// <summary>Server-side attempt counter; changes whenever a new board is generated.</summary>
    public int Attempt;

    /// <summary>Pipes: source A / sink B border cells and their outer sides (see <see cref="PipeEnds"/>).</summary>
    public int Source;
    public byte SourceSide;
    public int Sink;
    public byte SinkSide;

    /// <summary>
    /// Pipes: per viewer (player entity) the sequence number of the last <see cref="MiniGameRotateMessage"/> the server has
    /// processed from them. The client drops its pending local rotations up to that number and re-applies the rest
    /// on top of the server rotations (client-side prediction).
    /// </summary>
    public Dictionary<NetEntity, int> RotateAcks = new();

    public static readonly TimeSpan SuccessDisplayTime = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Minesweeper loss: length of the explosion sequence before the lock panel. The server keeps the lost board
    /// (joining viewers see it too) and raises <see cref="MiniGameLostEvent"/> after the same delay.
    /// </summary>
    public static readonly TimeSpan LossDisplayTime = TimeSpan.FromSeconds(3);

    public PipeEnds Ends => new(Source, SourceSide, Sink, SinkSide);

    public MiniGameBuiState(int size, byte[] types, byte[] rotations, TimeSpan endTime, bool lockedOut,
        MiniGameType game = MiniGameType.Pipes, int mines = 0, byte[]? cells = null, bool lost = false, bool retriesExhausted = false)
    {
        RetriesExhausted = retriesExhausted;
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
public sealed class MiniGameRotateMessage : BoundUserInterfaceMessage
{
    public int Index;
    public bool Clockwise;
    /// <summary>Client-chosen increasing sequence number, echoed back in <see cref="MiniGameBuiState.RotateAcks"/>.</summary>
    public int Seq;
    /// <summary><see cref="MiniGameBuiState.Attempt"/> the move was made on; moves on another board are ignored.</summary>
    public int Attempt;

    public MiniGameRotateMessage(int index, bool clockwise, int seq, int attempt)
    {
        Index = index;
        Clockwise = clockwise;
        Seq = seq;
        Attempt = attempt;
    }
}

/// <summary>
/// Client -> server (minesweeper): one move on the shared board.
/// <see cref="Action"/> is one of <see cref="MinesweeperPuzzle.ActionReveal"/>, <see cref="MinesweeperPuzzle.ActionMark"/>,
/// <see cref="MinesweeperPuzzle.ActionChord"/>.
/// </summary>
[Serializable, NetSerializable]
public sealed class MiniGameMinesweeperActionMessage : BoundUserInterfaceMessage
{
    public int X;
    public int Y;
    public byte Action;

    public MiniGameMinesweeperActionMessage(int x, int y, byte action)
    {
        X = x;
        Y = y;
        Action = action;
    }
}
