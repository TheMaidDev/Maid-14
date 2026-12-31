using System.Diagnostics.CodeAnalysis;
using Content.Goobstation.Common.Traits;
using Content.Shared._Shitmed.Body.Events;
using Content.Shared._Shitmed.Cybernetics;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._Maid.Body;

/// <summary>
/// Lets those who have no legs to stand on crawl on their arms. One leg is still enough to stand and limp.
/// </summary>
/// <remarks>
/// A leg without its foot is as good as no leg, an arm without its hand is as good as no arm,
/// and a limb that is still there but doesn't work counts as a lost one: its bone is completely broken,
/// it is a cybernetic limb switched off by an EMP, or the legs are paralyzed.
/// </remarks>
public sealed class LimbCrawlSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;
    [Dependency] private readonly SharedBodySystem _body = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly StandingStateSystem _standing = default!;

    // How well a leg with a damaged bone walks. One that doesn't work at all gives nothing, which leaves half the speed.
    public const float DamagedLegModifier = 0.8f;
    public const float CrackedLegModifier = 0.5f;

    // Crawling takes both arms and legs, so it only matters how many of them don't work, not which ones.
    public const float OneLimbLostModifier = 0.72f;
    public const float TwoLimbsLostModifier = 0.44f;
    public const float ThreeLimbsLostModifier = 0.22f;

    // What every limb with a damaged bone takes away on top of that, but it never gets worse than with one limb left.
    public const float DamagedLimbPenalty = 0.05f;
    public const float CrackedLimbPenalty = 0.15f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CrawlerComponent, BodyLimbsChangedEvent>(OnLimbsChanged);
        SubscribeLocalEvent<CrawlerComponent, BodyPartAddedEvent>(OnPartAdded);
        SubscribeLocalEvent<CrawlerComponent, BodyPartRemovedEvent>(OnPartRemoved);

        SubscribeLocalEvent<CrawlerComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);

        SubscribeLocalEvent<CyberneticsComponent, BodyPartEnableChangedEvent>(OnCyberneticsChanged);
        SubscribeLocalEvent<LegsParalyzedComponent, ComponentRemove>(OnParalysisRemoved);

        SubscribeLocalEvent<LimbCrawlComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<LimbCrawlComponent, StandUpAttemptEvent>(OnStandUpAttempt);
        SubscribeLocalEvent<LimbCrawlComponent, StandAttemptEvent>(OnStandAttempt);
    }

    private void OnLimbsChanged(Entity<CrawlerComponent> ent, ref BodyLimbsChangedEvent args)
    {
        if (!TerminatingOrDeleted(ent) && TryComp<BodyComponent>(ent, out var body))
        {
            UpdateLegsSpeed((ent, body));

            // Losing a leg only lays them down, so without this they would crawl as fast as they walk.
            if (_net.IsServer && args.Lost && body.LegEntities.Count < body.RequiredLegs && _standing.IsDown(ent))
                EnsureComp<KnockedDownComponent>(ent);
        }

        UpdateCrawling(ent, args.Lost);
    }

    private void OnPartAdded(Entity<CrawlerComponent> ent, ref BodyPartAddedEvent args)
    {
        // The body counts its legs after this event and raises BodyLimbsChangedEvent when it is done.
        if (args.Part.Comp.PartType != BodyPartType.Leg)
            OnPartChanged(ent, args.Part, false);
    }

    private void OnPartRemoved(Entity<CrawlerComponent> ent, ref BodyPartRemovedEvent args)
    {
        if (args.Part.Comp.PartType != BodyPartType.Leg)
            OnPartChanged(ent, args.Part, true);
    }

    private void OnPartChanged(EntityUid uid, Entity<BodyPartComponent> part, bool lost)
    {
        if (part.Comp.PartType == BodyPartType.Foot
            && !TerminatingOrDeleted(uid)
            && TryComp<BodyComponent>(uid, out var body))
            UpdateLegsSpeed((uid, body));

        UpdateCrawling(uid, lost);
    }

    private void OnCyberneticsChanged(Entity<CyberneticsComponent> ent, ref BodyPartEnableChangedEvent args)
    {
        if (!TryComp<BodyPartComponent>(ent, out var part)
            || part.Body is not { } uid
            || TerminatingOrDeleted(uid)
            || !HasComp<CrawlerComponent>(uid)
            || !TryComp<BodyComponent>(uid, out var body))
            return;

        if (part.PartType is BodyPartType.Leg or BodyPartType.Foot)
            UpdateLegsSpeed((uid, body));

        UpdateCrawling(uid, !args.Enabled);
    }

    private void OnParalysisRemoved(Entity<LegsParalyzedComponent> ent, ref ComponentRemove args)
    {
        if (_net.IsClient || TerminatingOrDeleted(ent) || !HasComp<CrawlerComponent>(ent))
            return;

        // The cured are put on their feet, even if they have none, so start over.
        RemComp<LimbCrawlComponent>(ent);
        UpdateCrawling(ent, true);
        _movement.RefreshMovementSpeedModifiers(ent);
    }

    private void OnState(Entity<LimbCrawlComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        ResetBaseSpeed(ent);
    }

    private void OnRefreshSpeed(Entity<CrawlerComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        var knockedDown = TryComp<KnockedDownComponent>(ent, out var knocked)
                          && knocked.LifeStage <= ComponentLifeStage.Running;

        if (TryComp<LimbCrawlComponent>(ent, out var crawl))
        {
            args.ModifySpeed(crawl.SpeedModifier, true);

            // Being knocked down already slows to the crawling speed, but some abilities end it early.
            if (!knockedDown)
                args.ModifySpeed(ent.Comp.SpeedModifier, true);

            return;
        }

        if (!TryComp<BodyComponent>(ent, out var body))
            return;

        if (IsParalyzed(ent))
            args.ModifySpeed(GetLimbsModifier((ent, body)), true);
        else if (knockedDown)
            args.ModifySpeed(GetLyingModifier((ent, body)), true);
    }

    private void OnStandUpAttempt(Entity<LimbCrawlComponent> ent, ref StandUpAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        args.Cancelled = true;
        args.Autostand = false;
        args.Message = (Loc.GetString("limb-crawl-stand-attempt"), PopupType.SmallCaution);
    }

    private void OnStandAttempt(Entity<LimbCrawlComponent> ent, ref StandAttemptEvent args)
    {
        args.Cancel();
    }

    private void UpdateCrawling(EntityUid uid, bool lost)
    {
        if (TerminatingOrDeleted(uid) || !TryComp<BodyComponent>(uid, out var body))
            return;

        TryComp<LimbCrawlComponent>(uid, out var crawl);

        // Paralysis keeps them down by itself, only their speed depends on the arms.
        if (crawl == null && IsParalyzed(uid))
        {
            ResetBaseSpeed(uid);
            _movement.RefreshMovementSpeedModifiers(uid);
            return;
        }

        // A new body gets its parts one by one, so nobody starts crawling just because a part was attached.
        float? modifier = null;
        if (crawl == null && !lost || !TryGetCrawlModifier((uid, body), out modifier))
        {
            if (crawl == null)
                _movement.RefreshMovementSpeedModifiers(uid); // They may be lying anyway
            else if (_net.IsServer)
                StopCrawling((uid, body));

            return;
        }

        if (_net.IsServer)
        {
            if (crawl == null)
                crawl = StartCrawling(uid);

            crawl.SpeedModifier = modifier.Value;
            Dirty(uid, crawl);
        }
        else if (crawl == null)
        {
            return;
        }

        ResetBaseSpeed(uid);
        _movement.RefreshMovementSpeedModifiers(uid);
    }

    private LimbCrawlComponent StartCrawling(EntityUid uid)
    {
        var crawl = AddComp<LimbCrawlComponent>(uid);

        _standing.Down(uid);
        EnsureComp<KnockedDownComponent>(uid);
        _stun.SetAutoStand(uid);

        return crawl;
    }

    private void StopCrawling(Entity<BodyComponent> ent)
    {
        RemComp<LimbCrawlComponent>(ent);
        UpdateLegsSpeed(ent);
        _movement.RefreshMovementSpeedModifiers(ent);

        if (HasComp<KnockedDownComponent>(ent))
            _stun.SetAutoStand(ent.Owner, true);
        else
            _standing.Stand(ent);
    }

    /// <summary>
    /// Counts the speed that the legs give.
    /// </summary>
    private void UpdateLegsSpeed(Entity<BodyComponent> ent)
    {
        if (ent.Comp.RequiredLegs <= 0)
            return;

        var walkSpeed = 0f;
        var sprintSpeed = 0f;
        var acceleration = 0f;
        foreach (var leg in ent.Comp.LegEntities)
        {
            if (!TryComp<MovementBodyPartComponent>(leg, out var movement) || !IsLegWorking(leg))
                continue;

            var modifier = GetLimbSeverity(leg, BodyPartType.Foot) switch
            {
                BoneSeverity.Damaged => DamagedLegModifier,
                BoneSeverity.Cracked => CrackedLegModifier,
                _ => 1f,
            };

            walkSpeed += movement.WalkSpeed * modifier;
            sprintSpeed += movement.SprintSpeed * modifier;
            acceleration += movement.Acceleration * modifier;
        }

        _movement.ChangeBaseSpeed(ent,
            walkSpeed / ent.Comp.RequiredLegs,
            sprintSpeed / ent.Comp.RequiredLegs,
            acceleration / ent.Comp.RequiredLegs);
    }

    /// <summary>
    /// The usual speed is the sum of what the legs give, which is nothing at all for those who have lost them.
    /// </summary>
    private void ResetBaseSpeed(EntityUid uid)
    {
        _movement.ChangeBaseSpeed(uid,
            MovementSpeedModifierComponent.DefaultBaseWalkSpeed,
            MovementSpeedModifierComponent.DefaultBaseSprintSpeed,
            MovementSpeedModifierComponent.DefaultAcceleration);
    }

    /// <summary>
    /// Returns false if the legs are still good enough to stand on.
    /// </summary>
    private bool TryGetCrawlModifier(Entity<BodyComponent> ent, [NotNullWhen(true)] out float? modifier)
    {
        modifier = null;

        if (ent.Comp.RequiredLegs <= 0 || !IsParalyzed(ent) && CountWorkingLegs(ent) > 0)
            return false;

        modifier = GetLimbsModifier(ent);
        return true;
    }

    /// <summary>
    /// How fast those who can stand crawl after lying down.
    /// </summary>
    private float GetLyingModifier(Entity<BodyComponent> ent)
    {
        var legs = ent.Comp.LegEntities.Count;
        if (legs == 0 || ent.Comp.RequiredLegs <= 0)
            return 1f;

        if (!TryComp<MovementSpeedModifierComponent>(ent, out var movement) || movement.BaseSprintSpeed <= 0f)
            return 1f;

        var healthySpeed = 0f;
        foreach (var leg in ent.Comp.LegEntities)
        {
            if (TryComp<MovementBodyPartComponent>(leg, out var legMovement))
                healthySpeed += legMovement.SprintSpeed;
        }

        // The legs that are gone would have given as much as the others.
        healthySpeed /= Math.Min(legs, ent.Comp.RequiredLegs);

        // The limp is a part of the base speed, crawling counts the limbs in its own way.
        return GetLimbsModifier(ent) * healthySpeed / movement.BaseSprintSpeed;
    }

    private int CountWorkingLegs(Entity<BodyComponent> ent)
    {
        var legs = 0;
        foreach (var leg in ent.Comp.LegEntities)
        {
            if (IsLegWorking(leg))
                legs++;
        }

        return legs;
    }

    /// <summary>
    /// What is left of the crawling speed with the arms and legs that still work.
    /// </summary>
    private float GetLimbsModifier(Entity<BodyComponent> ent)
    {
        var working = 0;
        var total = 0;
        var penalty = 0f;

        if (!IsParalyzed(ent))
        {
            foreach (var leg in ent.Comp.LegEntities)
            {
                if (!IsLegWorking(leg))
                    continue;

                working++;
                penalty += GetLimbPenalty(leg, BodyPartType.Foot);
            }
        }

        foreach (var (partId, part) in _body.GetBodyChildren(ent, ent.Comp))
        {
            if (part.PartType == BodyPartType.Arm && IsLimbWorking(partId, BodyPartType.Hand))
            {
                working++;
                penalty += GetLimbPenalty(partId, BodyPartType.Hand);
            }

            // The place for a limb stays when the limb is gone.
            foreach (var slot in part.Children.Values)
            {
                if (slot.Type is BodyPartType.Arm or BodyPartType.Leg)
                    total++;
            }
        }

        if (working == 0)
            return 0f;

        var modifier = (total - working) switch
        {
            <= 0 => 1f,
            1 => OneLimbLostModifier,
            2 => TwoLimbsLostModifier,
            _ => ThreeLimbsLostModifier,
        };

        return Math.Max(modifier - penalty, ThreeLimbsLostModifier);
    }

    private float GetLimbPenalty(EntityUid limb, BodyPartType endType)
    {
        return GetLimbSeverity(limb, endType) switch
        {
            BoneSeverity.Damaged => DamagedLimbPenalty,
            BoneSeverity.Cracked => CrackedLimbPenalty,
            _ => 0f,
        };
    }

    private bool IsParalyzed(EntityUid uid)
    {
        return TryComp<LegsParalyzedComponent>(uid, out var paralyzed)
               && paralyzed.LifeStage <= ComponentLifeStage.Running;
    }

    private bool IsLegWorking(EntityUid leg)
    {
        return IsLimbWorking(leg, BodyPartType.Foot);
    }

    /// <summary>
    /// The worst of what has happened to the bones of the limb and the foot or the hand it ends with.
    /// </summary>
    private BoneSeverity GetLimbSeverity(EntityUid limb, BodyPartType endType)
    {
        var severity = TryGetBone(limb, out var limbBone) ? limbBone.BoneSeverity : BoneSeverity.Normal;
        if (!TryComp<BodyPartComponent>(limb, out var part))
            return severity;

        foreach (var (slotId, slot) in part.Children)
        {
            if (slot.Type == endType
                && _container.TryGetContainer(limb, SharedBodySystem.GetPartSlotContainerId(slotId), out var container)
                && container.Count > 0
                && TryGetBone(container.ContainedEntities[0], out var endBone)
                && endBone.BoneSeverity > severity)
                severity = endBone.BoneSeverity;
        }

        return severity;
    }

    /// <param name="limb">An arm or a leg.</param>
    /// <param name="endType">What has to be attached to the limb, if it has a place for that.</param>
    private bool IsLimbWorking(EntityUid limb, BodyPartType endType)
    {
        if (!TryComp<BodyPartComponent>(limb, out var part) || !IsPartWorking(limb))
            return false;

        foreach (var (slotId, slot) in part.Children)
        {
            if (slot.Type != endType)
                continue;

            if (!_container.TryGetContainer(limb, SharedBodySystem.GetPartSlotContainerId(slotId), out var container)
                || container.Count == 0
                || !IsPartWorking(container.ContainedEntities[0]))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Returns false if the part is as good as lost, though it is still attached.
    /// </summary>
    private bool IsPartWorking(EntityUid part)
    {
        if (TryComp<CyberneticsComponent>(part, out var cybernetics) && cybernetics.Disabled)
            return false;

        return !TryGetBone(part, out var bone) || bone.BoneSeverity != BoneSeverity.Broken;
    }

    private bool TryGetBone(EntityUid part, [NotNullWhen(true)] out BoneComponent? bone)
    {
        bone = null;

        return TryComp<WoundableComponent>(part, out var woundable)
               && woundable.Bone is { Count: > 0 } bones
               && TryComp(bones.ContainedEntities[0], out bone);
    }
}
