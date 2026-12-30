namespace Content.Server._Maid.Shuttles;

/// <summary>
///     Raised on a mob right before an arriving shuttle smashes it (gibs a body, deletes anything else).
///     Lets the mob leave something behind or change how it dies.
/// </summary>
/// <param name="Shuttle">The arriving shuttle grid.</param>
[ByRefEvent]
public readonly record struct ShuttleSmashEvent(EntityUid Shuttle);
