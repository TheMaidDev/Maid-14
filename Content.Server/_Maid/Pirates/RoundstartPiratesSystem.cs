using System.Linq;
using System.Numerics;
using Content.Server.Administration.Managers;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.Cargo.Systems;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Rules;
using Content.Server.Spawners.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mind;
using Content.Shared.Station.Components;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Maid.Pirates;

public sealed class RoundstartPiratesSystem : GameRuleSystem<RoundstartPiratesComponent>
{
    private static readonly EntProtoId PirateBody = "MobHuman";

    [Dependency] private readonly AntagSelectionSystem _antags = default!;
    [Dependency] private readonly IBanManager _bans = default!;
    [Dependency] private readonly MapLoaderSystem _loader = default!;
    [Dependency] private readonly MetaDataSystem _metadata = default!;
    [Dependency] private readonly NamingSystem _naming = default!;
    [Dependency] private readonly PricingSystem _pricing = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RulePlayerSpawningEvent>(OnPlayerSpawning);
        SubscribeLocalEvent<RoundstartPiratesComponent, AntagSelectEntityEvent>(OnSelectEntity);
    }

    private void OnPlayerSpawning(RulePlayerSpawningEvent args)
    {
        var active = QueryActiveRules();
        while (active.MoveNext(out var uid, out _, out var rule, out _))
        {
            if (rule.Shuttle is not null || args.PlayerPool.Count == 0)
                continue;

            var selection = (Owner: uid, Comp: Comp<AntagSelectionComponent>(uid));
            var targetCount = Math.Clamp(args.PlayerPool.Count / rule.PlayersPerPirate, 1, rule.MaxPirates);
            var candidates = args.PlayerPool.Where(session =>
                session.AttachedEntity == null
                && _bans.GetRoleBans(session.UserId)?.Contains("Job:AntagRole") != true
                && _antags.IsSessionValid(selection, session, rule.Crew)).ToList();
            if (candidates.Count == 0 || !TryLoadShuttle(rule))
                continue;

            // The original preset chooses randomly from ready players who can play antagonists.
            RobustRandom.Shuffle(candidates);
            var assigned = 0;
            foreach (var session in candidates)
            {
                if (assigned == targetCount)
                    break;

                if (!_antags.TryMakeAntag(selection, session, rule.Crew, checkPref: false)
                    || !selection.Comp.AssignedSessions.Contains(session))
                    continue;

                args.PlayerPool.Remove(session);
                GameTicker.PlayerJoinGame(session);
                assigned++;
            }

            rule.InitialValue = _pricing.AppraiseGrid(rule.Shuttle!.Value, entity =>
            {
                rule.InitialItems.Add(entity);
                return true;
            });
        }
    }

    private bool TryLoadShuttle(RoundstartPiratesComponent rule)
    {
        Box2? stationBounds = null;
        var stations = EntityQueryEnumerator<StationDataComponent>();
        while (stations.MoveNext(out _, out var station))
        {
            foreach (var uid in station.Grids)
            {
                if (!TryComp<MapGridComponent>(uid, out var grid) || Transform(uid).MapID != GameTicker.DefaultMap)
                    continue;

                var bounds = _transform.GetWorldMatrix(uid).TransformBox(grid.LocalAABB);
                stationBounds = stationBounds?.Union(bounds) ?? bounds;
            }
        }

        if (stationBounds is not { } area)
            return false;

        var distance = MathF.Max(area.Width, area.Height) * 1.25f;
        var options = DeserializationOptions.Default with { InitializeMaps = true };
        if (!_loader.TryLoadGrid(GameTicker.DefaultMap, rule.ShuttlePath, out var shuttle, options,
                offset: area.Center + Vector2.One * distance))
        {
            Log.Error($"Could not load the privateer shuttle at {rule.ShuttlePath}.");
            return false;
        }

        var gridUid = shuttle.Value.Owner;
        var shipBounds = _transform.GetWorldMatrix(gridUid).TransformBox(shuttle.Value.Comp.LocalAABB);
        // The legacy offset alone can place a large shuttle over a small station's arrival point.
        var separation = Vector2.Max(Vector2.Zero, area.TopRight + Vector2.One * 4f - shipBounds.BottomLeft);
        if (separation != Vector2.Zero)
            _transform.SetWorldPosition(gridUid, _transform.GetWorldPosition(gridUid) + separation);

        rule.Shuttle = gridUid;
        var privateMarkers = new List<EntityUid>();
        var markers = EntityQueryEnumerator<SpawnPointComponent, TransformComponent, MetaDataComponent>();
        while (markers.MoveNext(out var marker, out _, out var transform, out var meta))
        {
            if (transform.GridUid != gridUid || meta.EntityPrototype?.ID != rule.SpawnMarker.Id)
                continue;

            rule.SpawnPoints.Add(transform.Coordinates);
            privateMarkers.Add(marker);
        }

        // The generic spawn fallback must not place station crew on these markers.
        foreach (var marker in privateMarkers)
            RemComp<SpawnPointComponent>(marker);

        if (rule.SpawnPoints.Count == 0)
            rule.SpawnPoints.Add(new EntityCoordinates(gridUid, Vector2.Zero));

        return true;
    }

    private void OnSelectEntity(Entity<RoundstartPiratesComponent> ent, ref AntagSelectEntityEvent args)
    {
        if (args.Handled || ent.Comp.SpawnPoints.Count == 0)
            return;

        var pirate = Spawn(PirateBody, RobustRandom.Pick(ent.Comp.SpawnPoints));
        var gender = RobustRandom.Prob(0.5f) ? Gender.Male : Gender.Female;
        _metadata.SetEntityName(pirate, _naming.GetName("Human", gender));
        args.Entity = pirate;
    }

    protected override void AppendRoundEndText(EntityUid uid, RoundstartPiratesComponent component,
        GameRuleComponent rule, ref RoundEndTextAppendEvent args)
    {
        if (component.Shuttle is not { } shuttle)
            return;

        var crew = Comp<AntagSelectionComponent>(uid).AssignedMinds;
        if (Deleted(shuttle))
        {
            args.AddLine(Loc.GetString("pirates-no-ship"));
        }
        else
        {
            var bodies = crew.Select(pirate => CompOrNull<MindComponent>(pirate.Item1)?.OwnedEntity)
                .OfType<EntityUid>().Where(body => !Deleted(body)).ToHashSet();
            var loot = new List<(EntityUid Item, double Value)>();
            var total = _pricing.AppraiseGrid(shuttle, entity => !bodies.Contains(entity), (entity, value) =>
            {
                if (value > 0 && !component.InitialItems.Contains(entity))
                    loot.Add((entity, value));
            });
            total += bodies.Sum(body => _pricing.GetPrice(body));

            args.AddLine(Loc.GetString("pirates-final-score", ("score", $"{total - component.InitialValue:F2}")));
            args.AddLine(Loc.GetString("pirates-final-score-2", ("finalPrice", $"{total:F2}")));
            args.AddLine("");
            args.AddLine(Loc.GetString("pirates-most-valuable"));

            foreach (var (item, value) in loot.OrderByDescending(entry => entry.Value).Take(5))
                args.AddLine(Loc.GetString("pirates-stolen-item-entry", ("entity", item), ("credits", $"{value:F2}")));

            if (loot.Count == 0)
                args.AddLine(Loc.GetString("pirates-stole-nothing"));
        }

        args.AddLine("");
        args.AddLine(Loc.GetString("pirates-list-start"));
        foreach (var (_, player, name) in _antags.GetAntagIdentifiers(uid))
            args.AddLine($"- {name} ({player.UserName})");
    }
}
