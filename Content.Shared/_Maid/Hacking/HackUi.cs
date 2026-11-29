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

    public HackBuiState(int size, byte[] types, byte[] rotations, TimeSpan endTime, bool lockedOut)
    {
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

/// <summary>DoAfter fired before the hack UI opens (see <see cref="HackableComponent.DoAfterDelay"/>).</summary>
[Serializable, NetSerializable]
public sealed partial class HackDoAfterEvent : Content.Shared.DoAfter.SimpleDoAfterEvent
{
}
