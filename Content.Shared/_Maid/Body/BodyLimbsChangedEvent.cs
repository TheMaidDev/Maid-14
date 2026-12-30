namespace Content.Shared._Maid.Body;

/// <summary>
/// Raised on a body after one of its legs was attached or lost, or after a bone in any of its parts has changed.
/// </summary>
/// <param name="Lost">Whether a limb has just stopped working, as opposed to being attached or healed.</param>
[ByRefEvent]
public readonly record struct BodyLimbsChangedEvent(bool Lost);
