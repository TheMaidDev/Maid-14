using Content.Server._Maid.NPC;
using Content.Server.NPC.HTN;
using Content.Shared._Maid.Turrets;
using Content.Shared.Damage;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Robust.Shared.Timing;

namespace Content.Server._Maid.Turrets;

/// <summary>
/// NPCs only target <see cref="RetaliationTurretComponent"/> turrets that recently damaged them,
/// and then fight back regardless of faction.
/// </summary>
public sealed class TurretRetaliationSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly NpcFactionSystem _faction = default!;

    private EntityQuery<RetaliationTurretComponent> _turretQuery;
    private EntityQuery<TurretGrudgeComponent> _grudgeQuery;

    private readonly List<EntityUid> _toRemove = new();

    public override void Initialize()
    {
        base.Initialize();

        _turretQuery = GetEntityQuery<RetaliationTurretComponent>();
        _grudgeQuery = GetEntityQuery<TurretGrudgeComponent>();

        SubscribeLocalEvent<HTNComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<MaidNpcSearchTargetsEvent>(OnSearchTargets);
    }

    private void OnDamageChanged(Entity<HTNComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased
            || args.Origin is not { } origin
            || origin == ent.Owner
            || !_turretQuery.TryComp(origin, out var turret))
            return;

        // Stray fire from a friendly turret does not start a fight.
        if (_faction.IsEntityFriendly(ent.Owner, origin))
            return;

        var grudge = EnsureComp<TurretGrudgeComponent>(ent);
        grudge.Grudges[origin] = _timing.CurTime + turret.GrudgeDuration;
        _faction.AggroEntity(ent.Owner, origin);
    }

    private void OnSearchTargets(ref MaidNpcSearchTargetsEvent args)
    {
        _grudgeQuery.TryComp(args.Searcher, out var grudge);

        _toRemove.Clear();
        foreach (var target in args.Targets)
        {
            if (_turretQuery.HasComp(target) && (grudge == null || !grudge.Grudges.ContainsKey(target)))
                _toRemove.Add(target);
        }

        foreach (var target in _toRemove)
        {
            args.Targets.Remove(target);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<TurretGrudgeComponent>();
        while (query.MoveNext(out var uid, out var grudge))
        {
            _toRemove.Clear();
            foreach (var (turret, end) in grudge.Grudges)
            {
                if (end <= now || TerminatingOrDeleted(turret))
                    _toRemove.Add(turret);
            }

            foreach (var turret in _toRemove)
            {
                grudge.Grudges.Remove(turret);
                _faction.DeAggroEntity((uid, CompOrNull<FactionExceptionComponent>(uid)), turret);
            }

            if (grudge.Grudges.Count == 0)
                RemCompDeferred<TurretGrudgeComponent>(uid);
        }
    }
}
