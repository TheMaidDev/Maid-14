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

/// <summary>DoAfter fired before the hack UI opens (see <see cref="HackableComponent.DoAfterDelay"/>).</summary>
[Serializable, NetSerializable]
public sealed partial class HackDoAfterEvent : Content.Shared.DoAfter.SimpleDoAfterEvent
{
}
