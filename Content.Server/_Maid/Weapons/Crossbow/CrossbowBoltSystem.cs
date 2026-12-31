using System.Numerics;
using Content.Server.Administration.Logs;
using Content.Server.Buckle.Systems;
using Content.Server.Damage.Systems;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.Effects;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Throwing;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;

namespace Content.Server._Maid.Weapons.Crossbow;

/// <summary>
/// Handles the flight of a crossbow bolt: the damage, sticking into the target and carrying the victim to the nearest wall.
/// </summary>
public sealed class CrossbowBoltSystem : EntitySystem
{
    [Dependency] private readonly IAdminLogManager _adminLog = default!;
    [Dependency] private readonly BuckleSystem _buckle = default!;
    [Dependency] private readonly SharedColorFlashEffectSystem _color = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly GunSystem _gun = default!;
    [Dependency] private readonly ImpaledSystem _impaled = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedProjectileSystem _projectile = default!;
    [Dependency] private readonly PullingSystem _pulling = default!;
    [Dependency] private readonly TransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CrossbowBoltComponent, ThrownEvent>(OnThrown);
        SubscribeLocalEvent<CrossbowBoltComponent, ThrowDoHitEvent>(OnHit);
        SubscribeLocalEvent<CrossbowBoltComponent, LandEvent>(OnLand);
        SubscribeLocalEvent<CrossbowBoltComponent, StopThrowEvent>(OnStopThrow);
        SubscribeLocalEvent<CrossbowBoltComponent, EntParentChangedMessage>(OnParentChanged);
        SubscribeLocalEvent<CrossbowBoltComponent, EntGotInsertedIntoContainerMessage>(OnInsertedIntoContainer);
        SubscribeLocalEvent<CrossbowBoltComponent, GettingPickedUpAttemptEvent>(OnPickupAttempt);
        SubscribeLocalEvent<CrossbowBoltComponent, EntityTerminatingEvent>(OnTerminating);
    }

    /// <summary>
    /// Makes a bolt out of an item that is about to be thrown.
    /// </summary>
    public void Prepare(EntityUid uid, DamageSpecifier damage, bool impales, Angle angle, Vector2 embedOffset)
    {
        var bolt = EnsureComp<CrossbowBoltComponent>(uid);
        bolt.Damage = damage;
        bolt.Impales = impales;

        // Sticking is decided here: the default one would nail the bolt to the first mob it meets.
        var embeddable = EnsureComp<EmbeddableProjectileComponent>(uid);
        embeddable.EmbedOnThrow = false;
        embeddable.Offset = embedOffset;
        Dirty(uid, embeddable);

        if (HasComp<ThrowingAngleComponent>(uid))
            return;

        var throwingAngle = AddComp<ThrowingAngleComponent>(uid);
        throwingAngle.Angle = angle;
        Dirty(uid, throwingAngle);
        bolt.RemoveThrowingAngle = true;
    }

    private void OnThrown(Entity<CrossbowBoltComponent> ent, ref ThrownEvent args)
    {
        if (!ent.Comp.RemoveThrowingAngle)
            return;

        // It already turned the bolt, and a rod thrown by hand should tumble as usual.
        ent.Comp.RemoveThrowingAngle = false;
        RemComp<ThrowingAngleComponent>(ent);
    }

    private void OnHit(Entity<CrossbowBoltComponent> ent, ref ThrowDoHitEvent args)
    {
        var target = args.Target;
        if (args.Handled || TerminatingOrDeleted(target) || target == args.Component.Thrower || target == ent.Comp.Victim || IsEmbedded(ent))
            return;

        DealDamage(ent, target, args.Component.Thrower);

        // Broken glass does not stop the bolt.
        if (TerminatingOrDeleted(target) || EntityManager.IsQueuedForDeletion(target))
            return;

        if (HasComp<MobStateComponent>(target))
        {
            if (ent.Comp.Victim == null && ent.Comp.Impales && TryImpale(ent, target))
                return;

            Free(ent);
        }

        Embed(ent, target);
    }

    private void OnLand(Entity<CrossbowBoltComponent> ent, ref LandEvent args)
    {
        ent.Comp.Landed = true;
    }

    private void OnStopThrow(Entity<CrossbowBoltComponent> ent, ref StopThrowEvent args)
    {
        ent.Comp.Landed = true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Bolts can stop in the middle of the physics step, when their bodies must not be changed.
        var query = EntityQueryEnumerator<CrossbowBoltComponent>();
        while (query.MoveNext(out var uid, out var bolt))
        {
            if (!bolt.Landed)
                continue;

            bolt.Landed = false;
            EndFlight((uid, bolt));
        }
    }

    private void EndFlight(Entity<CrossbowBoltComponent> ent)
    {
        // The flight timer keeps running after the bolt stuck into something.
        if (IsEmbedded(ent) || TerminatingOrDeleted(ent))
            return;

        // Did not reach a wall: the victim falls down with the bolt inside.
        if (ent.Comp.Victim is { } victim)
        {
            Free(ent);
            Embed(ent, victim);
            return;
        }

        if (!_container.IsEntityInContainer(ent))
            RemComp<EmbeddableProjectileComponent>(ent);

        RemCompDeferred<CrossbowBoltComponent>(ent);
    }

    private void OnParentChanged(Entity<CrossbowBoltComponent> ent, ref EntParentChangedMessage args)
    {
        // Pulled out, or the wall behind the victim is gone.
        if (ent.Comp.Pinned)
            Free(ent);
    }

    private void OnInsertedIntoContainer(Entity<CrossbowBoltComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        Free(ent);
        RemCompDeferred<CrossbowBoltComponent>(ent);
    }

    private void OnPickupAttempt(Entity<CrossbowBoltComponent> ent, ref GettingPickedUpAttemptEvent args)
    {
        if (ent.Comp.Victim != null)
            args.Cancel();
    }

    private void OnTerminating(Entity<CrossbowBoltComponent> ent, ref EntityTerminatingEvent args)
    {
        // The victim is attached to the bolt and would be deleted together with it.
        Free(ent);
    }

    private void DealDamage(Entity<CrossbowBoltComponent> ent, EntityUid target, EntityUid? thrower)
    {
        var dealt = _damageable.TryChangeDamage(target, ent.Comp.Damage * _damageable.UniversalThrownDamageModifier, origin: thrower);
        _gun.PlayImpactSound(target, dealt, null, false);

        if (dealt is not { Empty: false })
            return;

        _color.RaiseEffect(Color.Red, [target], Filter.Pvs(target, entityManager: EntityManager));

        if (HasComp<MobStateComponent>(target))
            _adminLog.Add(LogType.ThrowHit, $"{ToPrettyString(target):target} received {dealt.GetTotal():damage} damage from a crossbow bolt shot by {ToPrettyString(thrower):user}");
    }

    private bool TryImpale(Entity<CrossbowBoltComponent> ent, EntityUid target)
    {
        // Things too heavy to be pulled are too heavy to be carried away as well.
        if (!HasComp<InputMoverComponent>(target)
            || !HasComp<PullableComponent>(target)
            || _impaled.IsImpaled(target)
            || _container.IsEntityInContainer(target)
            || !TryComp<PhysicsComponent>(target, out var body)
            || body.BodyType == BodyType.Static
            || !TryComp<PhysicsComponent>(ent, out var boltBody))
        {
            return false;
        }

        if (_buckle.IsBuckled(target) && !_buckle.TryUnbuckle(target, target, popup: false))
            return false;

        _pulling.StopAllPulls(target);

        ent.Comp.VictimBodyType = body.BodyType;
        _physics.SetLinearVelocity(target, Vector2.Zero, body: body);
        _physics.SetBodyType(target, BodyType.Static, body: body);

        _transform.AttachToGridOrMap(target);
        _transform.SetWorldPosition(target, _transform.GetWorldPosition(ent));
        _transform.SetParent(target, ent);

        ent.Comp.Victim = target;
        _impaled.Impale(target, ent);
        _physics.SetLinearVelocity(ent, boltBody.LinearVelocity / 2, body: boltBody);
        return true;
    }

    private void Embed(Entity<CrossbowBoltComponent> ent, EntityUid target)
    {
        if (!TryComp<EmbeddableProjectileComponent>(ent, out var embeddable))
            return;

        var velocity = CompOrNull<PhysicsComponent>(ent)?.LinearVelocity ?? Vector2.Zero;
        _projectile.EmbedAttach(ent, target, null, embeddable);
        ent.Comp.Pinned = ent.Comp.Victim != null;

        if (!HasComp<MobStateComponent>(target))
            KeepReachable(ent, target, velocity);
    }

    /// <summary>
    /// Pulls the bolt back until its middle is in front of the wall: nobody could reach it, or the victim on it, inside of the wall.
    /// </summary>
    private void KeepReachable(EntityUid bolt, EntityUid target, Vector2 velocity)
    {
        if (velocity.LengthSquared() < 0.01f)
            return;

        const float step = 0.05f;
        const int maxSteps = 20;

        var back = -Vector2.Normalize(velocity) * step;
        var bounds = _lookup.GetWorldAABB(target);
        var position = _transform.GetWorldPosition(bolt);
        for (var i = 0; i < maxSteps && bounds.Contains(position); i++)
        {
            position += back;
        }

        // Setting the world position would attach the bolt back to the grid.
        _transform.SetLocalPosition(bolt, Vector2.Transform(position, _transform.GetInvWorldMatrix(target)));
    }

    private bool IsEmbedded(EntityUid bolt)
    {
        return CompOrNull<EmbeddableProjectileComponent>(bolt)?.EmbeddedIntoUid != null;
    }

    /// <summary>
    /// Lets the victim of the bolt go.
    /// </summary>
    private void Free(Entity<CrossbowBoltComponent> ent)
    {
        if (ent.Comp.Victim is not { } victim)
            return;

        ent.Comp.Victim = null;
        ent.Comp.Pinned = false;

        if (TerminatingOrDeleted(victim))
            return;

        var xform = Transform(victim);
        if (xform.ParentUid == ent.Owner)
        {
            // The whole map is being deleted.
            if (TerminatingOrDeleted(xform.GridUid) && TerminatingOrDeleted(xform.MapUid))
                return;

            _transform.AttachToGridOrMap(victim, xform);
        }

        if (TryComp<PhysicsComponent>(victim, out var body))
        {
            _physics.SetBodyType(victim, ent.Comp.VictimBodyType, body: body, xform: xform);
            _physics.WakeBody(victim, body: body);
        }

        _impaled.Release(victim);
    }

    public void FreeVictim(EntityUid bolt)
    {
        if (TryComp<CrossbowBoltComponent>(bolt, out var comp))
            Free((bolt, comp));
    }

    public bool IsPinned(EntityUid bolt)
    {
        return CompOrNull<CrossbowBoltComponent>(bolt)?.Pinned == true;
    }
}
