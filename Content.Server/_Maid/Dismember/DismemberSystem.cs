using Content.Server.Chat.Systems;
using Content.Shared._Maid.Dismember;
using Content.Shared.Actions;
using Content.Shared.Buckle.Components;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared._Shitmed.Damage;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Damage.Prototypes;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Jittering;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Maid.Dismember;

/// <summary>
/// Pudge's Dismember: a channeled stun that pulls the victim in, bites it every tick and heals the caster.
/// The channel itself is a do-after on the caster (progress bar, breaks on move and on losing the ability to act);
/// this system ticks damage, pull and effects while that do-after runs.
/// </summary>
public sealed class DismemberSystem : EntitySystem
{
    private static readonly ProtoId<DamageGroupPrototype> BruteGroup = "Brute";

    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly SharedJitteringSystem _jitter = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly RotateToFaceSystem _rotate = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DismemberAbilityComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<DismemberAbilityComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<DismemberAbilityComponent, DismemberActionEvent>(OnAction);
        SubscribeLocalEvent<DismemberAbilityComponent, DismemberDoAfterEvent>(OnDoAfter);
    }

    private void OnMapInit(Entity<DismemberAbilityComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent.Owner, ref ent.Comp.ActionEntity, ent.Comp.Action);
    }

    private void OnShutdown(Entity<DismemberAbilityComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.ActionEntity);
        StopChannel(ent.Owner);
    }

    private void OnAction(Entity<DismemberAbilityComponent> ent, ref DismemberActionEvent args)
    {
        if (args.Handled)
            return;

        var caster = ent.Owner;
        var target = args.Target;

        if (HasComp<DismemberChannelingComponent>(caster))
            return;

        if (!TryComp<MobStateComponent>(target, out var mobState) || _mobState.IsDead(target, mobState))
        {
            _popup.PopupEntity(Loc.GetString("dismember-fail-dead"), caster, caster);
            return;
        }

        var doAfterArgs = new DoAfterArgs(EntityManager, caster, ent.Comp.ChannelDuration, new DismemberDoAfterEvent(), caster, target: target)
        {
            // The do-after's own move check also fires when the victim moves, and the pull always moves it.
            // Caster movement is checked in Update instead.
            BreakOnMove = false,
            BreakOnDamage = false,
            NeedHand = false,
            DistanceThreshold = ent.Comp.BreakDistance,
            RequireCanInteract = true,
            BlockDuplicate = true,
            CancelDuplicate = false,
            MultiplyDelay = false,
        };

        if (!_doAfter.TryStartDoAfter(doAfterArgs, out var doAfterId))
            return;

        args.Handled = true;

        var now = _timing.CurTime;
        var channel = EnsureComp<DismemberChannelingComponent>(caster);
        channel.Target = target;
        channel.DoAfter = doAfterId.Value;
        channel.NextTick = now;
        channel.EndTime = now + ent.Comp.ChannelDuration;
        channel.TotalDealt = 0f;
        channel.CasterPosition = Transform(caster).Coordinates;

        if (ent.Comp.ActionEntity is { } action)
            _actions.SetToggled(action, true);

        _rotate.TryFaceCoordinates(caster, _transform.GetWorldPosition(target));
        _jitter.DoJitter(target, ent.Comp.ChannelDuration, true, 8f, 10f);
        _audio.PlayPvs(ent.Comp.CastSound, target, AudioParams.Default.WithVolume(2f).WithVariation(0.1f));

        var casterName = Identity.Entity(caster, EntityManager);
        var targetName = Identity.Entity(target, EntityManager);
        _popup.PopupEntity(Loc.GetString("dismember-start-others", ("user", casterName), ("target", targetName)),
            target, Filter.PvsExcept(target).RemovePlayerByAttachedEntity(caster), true, PopupType.MediumCaution);
        _popup.PopupEntity(Loc.GetString("dismember-start-target", ("user", casterName)), target, target, PopupType.LargeCaution);
        _popup.PopupEntity(Loc.GetString("dismember-start-user", ("target", targetName)), caster, caster, PopupType.Medium);

        if (ent.Comp.Shouts.Count > 0)
        {
            var shout = Loc.GetString(_random.Pick(ent.Comp.Shouts));
            _chat.TrySendInGameICMessage(caster, shout, InGameICChatType.Speak, ChatTransmitRange.Normal, ignoreActionBlocker: true);
        }
    }

    private void OnDoAfter(Entity<DismemberAbilityComponent> ent, ref DismemberDoAfterEvent args)
    {
        if (!TryComp<DismemberChannelingComponent>(ent, out var channel) || channel.DoAfter != args.DoAfter.Id)
            return;

        // The do-after can finish a frame before the last scheduled bite; land it so a full channel always deals all of them.
        if (!args.Cancelled && channel.NextTick <= channel.EndTime && Exists(channel.Target))
            Bite(ent, channel);

        if (!args.Cancelled && Exists(channel.Target))
            _audio.PlayPvs(ent.Comp.EndSound, ent.Owner);

        StopChannel(ent.Owner);
    }

    private void StopChannel(EntityUid caster)
    {
        if (!TryComp<DismemberChannelingComponent>(caster, out var channel))
            return;

        _doAfter.Cancel(channel.DoAfter);
        RemComp<DismemberChannelingComponent>(caster);

        if (TryComp<DismemberAbilityComponent>(caster, out var ability) && ability.ActionEntity is { } action)
            _actions.SetToggled(action, false);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<DismemberChannelingComponent, DismemberAbilityComponent>();
        while (query.MoveNext(out var uid, out var channel, out var ability))
        {
            var target = channel.Target;
            if (TerminatingOrDeleted(target) || !_doAfter.IsRunning(channel.DoAfter))
            {
                StopChannel(uid);
                continue;
            }

            if (!_transform.InRange(Transform(uid).Coordinates, channel.CasterPosition, ability.MoveBreakThreshold))
            {
                StopChannel(uid);
                continue;
            }

            Pull((uid, ability), target, frameTime);

            if (now < channel.NextTick || now > channel.EndTime)
                continue;

            Bite((uid, ability), channel);

            if (_mobState.IsDead(target))
            {
                _popup.PopupEntity(Loc.GetString("dismember-killed", ("target", Identity.Entity(target, EntityManager))),
                    target, PopupType.LargeCaution);
                _doAfter.Cancel(channel.DoAfter);
                _audio.PlayPvs(ability.EndSound, uid);
                StopChannel(uid);
            }
        }
    }

    private void Bite(Entity<DismemberAbilityComponent> ent, DismemberChannelingComponent channel)
    {
        var target = channel.Target;
        channel.NextTick += ent.Comp.TickInterval;

        // Keep the victim helpless for the rest of the channel, a little past the next bite.
        var stun = channel.EndTime - _timing.CurTime;
        if (stun > ent.Comp.TickInterval)
            stun = ent.Comp.TickInterval;
        _stun.TryUpdateStunDuration(target, stun + TimeSpan.FromSeconds(0.15));

        _rotate.TryFaceCoordinates(ent.Owner, _transform.GetWorldPosition(target));
        SpawnAttachedTo(ent.Comp.BiteEffect, Transform(target).Coordinates);
        _audio.PlayPvs(ent.Comp.BiteSound, target, AudioParams.Default.WithVariation(0.15f));

        if (!TryComp<DamageableComponent>(target, out var targetDamage))
            return;

        // Measured on the victim's total: with body parts the returned delta doesn't reflect what was dealt.
        var before = targetDamage.TotalDamage;
        _damageable.TryChangeDamage(target, ent.Comp.DamagePerTick, damageable: targetDamage, origin: ent.Owner, canMiss: false);
        var amount = (targetDamage.TotalDamage - before).Float();
        if (amount <= 0f)
            return;

        channel.TotalDealt += amount;

        var heal = amount * ent.Comp.HealFraction;
        if (heal <= 0f)
            return;

        HealBrute(ent.Owner, heal);
    }

    /// <summary>
    /// Heals brute damage the caster actually has, proportionally per type, so none of the heal is wasted on
    /// damage types it doesn't have (a plain group heal splits evenly over all brute types).
    /// </summary>
    private void HealBrute(EntityUid uid, float amount)
    {
        if (!TryComp<DamageableComponent>(uid, out var damageable))
            return;

        var heal = new DamageSpecifier();
        var total = 0f;
        foreach (var type in _proto.Index(BruteGroup).DamageTypes)
        {
            if (damageable.Damage.DamageDict.TryGetValue(type, out var value) && value > 0)
            {
                heal.DamageDict[type] = value;
                total += value.Float();
            }
        }

        if (total <= 0f)
            return;

        heal *= -MathF.Min(amount, total) / total;
        _damageable.TryChangeDamage(uid, heal, ignoreResistances: true, interruptsDoAfters: false, damageable: damageable,
            origin: uid, canMiss: false, targetPart: TargetBodyPart.All, ignoreBlockers: true,
            splitDamage: SplitDamageBehavior.SplitEnsureAllDamaged);
    }

    private void Pull(Entity<DismemberAbilityComponent> ent, EntityUid target, float frameTime)
    {
        if (TryComp<BuckleComponent>(target, out var buckle) && buckle.Buckled)
            return;

        var casterXform = Transform(ent);
        var targetXform = Transform(target);
        if (casterXform.MapID != targetXform.MapID)
            return;

        var casterPos = _transform.GetWorldPosition(casterXform);
        var targetPos = _transform.GetWorldPosition(targetXform);
        var delta = casterPos - targetPos;
        var distance = delta.Length();
        if (distance <= ent.Comp.PullMinDistance)
            return;

        var step = MathF.Min(ent.Comp.PullSpeed * frameTime, distance - ent.Comp.PullMinDistance);
        _transform.SetWorldPosition((target, targetXform), targetPos + delta / distance * step);
    }
}
