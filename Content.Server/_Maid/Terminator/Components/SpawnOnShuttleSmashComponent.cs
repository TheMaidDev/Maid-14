using Robust.Shared.Prototypes;

namespace Content.Server._Maid.Terminator.Components;

/// <summary>
///     Spawns an entity where this mob is smashed by an arriving shuttle,
///     and optionally skips the mob's <see cref="SpawnOnGibComponent"/> (no second form under a shuttle).
/// </summary>
[RegisterComponent]
public sealed partial class SpawnOnShuttleSmashComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Prototype;

    /// <summary>
    ///     Removes <see cref="SpawnOnGibComponent"/> before the gib, so the shuttle kills the mob outright.
    /// </summary>
    [DataField]
    public bool SkipSpawnOnGib = true;
}
