using Content.Goobstation.Maths.FixedPoint;
using Content.Server.Body.Systems;
using Content.Server.Popups;
using Content.Shared._Maid.Weapons.Melee.BloodDagger;
using Content.Shared._Shitmed.Damage;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Examine;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Maid.Weapons.Melee.BloodDagger;

public sealed class BloodDaggerSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;

    [Dependency] private readonly BloodstreamSystem _bloodstream = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solution = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BloodDaggerComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<BloodDaggerComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<BloodstreamComponent, AttackedEvent>(OnAttacked);
    }

    private void OnExamined(Entity<BloodDaggerComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("blood-dagger-examine", ("chance", MathF.Round(ent.Comp.CritChance * 100))));
    }

    private void OnMeleeHit(Entity<BloodDaggerComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit)
            return;

        ent.Comp.Drains.Clear();

        foreach (var target in args.HitEntities)
        {
            // Walls and corpses can't be used to build up the chance
            if (!TryComp<MobStateComponent>(target, out var mobState) || _mobState.IsDead(target, mobState))
                continue;

            if (!RollCrit(ent.Comp))
                return;

            var drain = FixedPoint2.New(_random.Next(ent.Comp.MinDrain, ent.Comp.MaxDrain + 1));
            var bonus = args.BaseDamage.GetTotal() * (ent.Comp.CritMultiplier - 1f) + drain;

            args.BonusDamage = new DamageSpecifier(_proto.Index(ent.Comp.CritType), bonus);

            // The hit can still be blocked, so the blood is drained in OnAttacked
            ent.Comp.Drains[target] = drain;

            _popup.PopupEntity(Loc.GetString("blood-dagger-crit", ("damage", bonus.ToString())),
                args.User,
                args.User,
                PopupType.MediumCaution);
        }
    }

    private void OnAttacked(Entity<BloodstreamComponent> ent, ref AttackedEvent args)
    {
        if (!TryComp<BloodDaggerComponent>(args.Used, out var dagger)
            || !dagger.Drains.Remove(ent, out var drain)
            || !_solution.TryGetSolution(ent.Owner, ent.Comp.BloodSolutionName, out _, out var blood))
            return;

        drain = FixedPoint2.Min(drain, blood.Volume);
        if (drain <= FixedPoint2.Zero)
            return;

        _bloodstream.TryModifyBloodLevel(ent.AsNullable(), -drain);
        _bloodstream.TryModifyBloodLevel(args.User, drain);
        _damageable.TryChangeDamage(args.User,
            new DamageSpecifier(_proto.Index(dagger.HealGroup), -drain * dagger.HealPerDrain),
            ignoreResistances: true,
            interruptsDoAfters: false,
            targetPart: TargetBodyPart.All,
            splitDamage: SplitDamageBehavior.SplitEnsureAll);
    }

    private bool RollCrit(BloodDaggerComponent comp)
    {
        if (_random.NextFloat() < comp.CritChance + comp.CritChancePerMiss * comp.Misses)
        {
            comp.Misses = 0;
            return true;
        }

        comp.Misses++;
        return false;
    }
}
