using Robust.Shared.Serialization;

namespace Content.Shared.CriminalRecords
{
    [Serializable, NetSerializable]
    public sealed class RecordsLoginMessage : BoundUserInterfaceMessage;

    // Record data must only reach the actor who inserted the card.
    [Serializable, NetSerializable]
    public sealed class PrivateRecordsMessage(CriminalRecordsConsoleState state) : BoundUserInterfaceMessage
    {
        public readonly CriminalRecordsConsoleState State = state;
    }
}

namespace Content.Shared.CriminalRecords.Components
{
    public sealed partial class CriminalRecordsConsoleComponent
    {
        public EntityUid? RecordsUser;
        public EntityUid? RecordsCard;
    }
}
