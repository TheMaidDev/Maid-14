using Content.Server.Antag.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Maid.Pirates;

[RegisterComponent]
public sealed partial class RoundstartPiratesComponent : Component
{
    [DataField(required: true)]
    public ResPath ShuttlePath;

    [DataField(required: true)]
    public EntProtoId SpawnMarker;

    [DataField(required: true)]
    public AntagSelectionDefinition Crew;

    [DataField]
    public int PlayersPerPirate = 5;

    [DataField]
    public int MaxPirates = 6;

    public EntityUid? Shuttle;
    public readonly List<EntityCoordinates> SpawnPoints = new();
    public readonly HashSet<EntityUid> InitialItems = new();
    public double InitialValue;
}
