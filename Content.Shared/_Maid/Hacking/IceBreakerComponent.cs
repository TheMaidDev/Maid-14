namespace Content.Shared._Maid.Hacking;

/// <summary>
/// Hacker key ("I.C.E. Breaker"). Used on an entity with <see cref="HackableComponent"/> it applies the
/// successful-hack effect directly: no minigame, and it also works on an entity that is hack-locked after
/// running out of <see cref="HackableComponent.RetryCount"/>. Server logic is in the server <c>HackableSystem</c>.
/// </summary>
[RegisterComponent]
public sealed partial class IceBreakerComponent : Component
{
    /// <summary>Remaining uses. Null = unlimited. At 0 the key no longer works.</summary>
    [DataField]
    public int? Charges;

    /// <summary>Do-after before the hack applies (seconds). 0 = instant.</summary>
    [DataField]
    public float Delay = 0.5f;
}
