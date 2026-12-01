using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Maid.Hacking;

/// <summary>DoAfter of an I.C.E. Breaker used on a hackable entity (see <see cref="IceBreakerComponent"/>).</summary>
[Serializable, NetSerializable]
public sealed partial class IceBreakerDoAfterEvent : SimpleDoAfterEvent
{
}

/// <summary>DoAfter fired before the hack UI opens (see <see cref="HackableComponent.DoAfterDelay"/>).</summary>
[Serializable, NetSerializable]
public sealed partial class HackDoAfterEvent : SimpleDoAfterEvent
{
}
