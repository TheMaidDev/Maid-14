using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Maid.BloodCult;

[Serializable, NetSerializable]
public enum CultRuneUiKey : byte
{
    Draw,
    Teleport,
    Summon,
    Construct,
}

[Serializable, NetSerializable]
public sealed record CultRuneOption(EntProtoId Rune, string Name, bool NeedsLabel);

[Serializable, NetSerializable]
public sealed record CultRuneDestination(NetEntity Rune, string Label);

[Serializable, NetSerializable]
public sealed class CultRuneDrawState(List<CultRuneOption> options) : BoundUserInterfaceState
{
    public readonly List<CultRuneOption> Options = options;
}

[Serializable, NetSerializable]
public sealed class CultRuneTravelState(List<CultRuneDestination> destinations) : BoundUserInterfaceState
{
    public readonly List<CultRuneDestination> Destinations = destinations;
}

[Serializable, NetSerializable]
public sealed class CultRuneDrawMessage(EntProtoId rune, string label) : BoundUserInterfaceMessage
{
    public readonly EntProtoId Rune = rune;
    public readonly string Label = label;
}

[Serializable, NetSerializable]
public sealed class CultRuneTravelMessage(NetEntity destination) : BoundUserInterfaceMessage
{
    public readonly NetEntity Destination = destination;
}

[Serializable, NetSerializable]
public sealed partial class CultRuneDrawDoAfterEvent : DoAfterEvent
{
    public readonly EntProtoId Rune;
    public readonly string Label;

    public CultRuneDrawDoAfterEvent(EntProtoId rune, string label)
    {
        Rune = rune;
        Label = label;
    }

    public override DoAfterEvent Clone() => new CultRuneDrawDoAfterEvent(Rune, Label);
}

[Serializable, NetSerializable]
public sealed partial class CultRuneEraseDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class CultSummonDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed record CultRuneSummonTarget(NetEntity Entity, string Name);

[Serializable, NetSerializable]
public sealed class CultRuneSummonState(List<CultRuneSummonTarget> targets) : BoundUserInterfaceState
{
    public readonly List<CultRuneSummonTarget> Targets = targets;
}

[Serializable, NetSerializable]
public sealed class CultRuneSummonMessage(NetEntity target) : BoundUserInterfaceMessage
{
    public readonly NetEntity Target = target;
}
