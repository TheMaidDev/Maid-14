using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Stack;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared._Maid.Weapons;
using Content.Shared._Maid.Weapons.Crossbow;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Robust.Shared.Map;

namespace Content.Server._Maid.Weapons.Crossbow;

public sealed class CrossbowSystem : SharedCrossbowSystem
{
    [Dependency] private readonly BatterySystem _battery = default!;
    [Dependency] private readonly CrossbowBoltSystem _bolt = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly ItemSlotsSystem _slots = default!;
    [Dependency] private readonly RiggableSystem _riggable = default!;
    [Dependency] private readonly StackSystem _stack = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CrossbowComponent, InteractUsingEvent>(OnInteractUsing, before: [typeof(GunSystem), typeof(ItemSlotsSystem)]);
        SubscribeLocalEvent<CrossbowComponent, UseInHandEvent>(OnUseInHand, before: [typeof(GunSystem)]);
        SubscribeLocalEvent<CrossbowComponent, GunThrowAmmoEvent>(OnThrowAmmo);
    }

    protected override void LoadBolt(Entity<CrossbowComponent> ent, EntityUid stack, EntityUid user, EntityCoordinates click)
    {
        if (_stack.Split(stack, 1, Transform(user).Coordinates) is not { } rod)
            return;

        var ev = new InteractUsingEvent(user, rod, ent, click);
        RaiseLocalEvent(ent, ev);

        if (!Container.IsEntityInContainer(rod))
            _hands.PickupOrDrop(user, rod);
    }

    protected override void InsertCrystal(Entity<CrossbowComponent> ent, EntityUid stack, EntityUid user)
    {
        if (_stack.Split(stack, 1, Transform(user).Coordinates) is not { } crystal)
            return;

        if (!_slots.TryInsert(ent, ent.Comp.CrystalSlot, crystal, user))
            _hands.PickupOrDrop(user, crystal);
    }

    private void OnThrowAmmo(Entity<CrossbowComponent> ent, ref GunThrowAmmoEvent args)
    {
        if (args.Direction.LengthSquared() < 0.0001f)
            return;

        var power = TakePower(ent);
        var damage = ent.Comp.Damage + ent.Comp.PoweredDamage * power;

        _bolt.Prepare(args.Ammo, damage, power > 0f, ent.Comp.BoltAngle, ent.Comp.EmbedOffset);
        args.Direction = args.Direction.Normalized() * ent.Comp.FlyDistance * (1f + power);
    }

    /// <summary>
    /// Discharges the cell and returns the power of the shot, where 1 is a full charge without any improvements.
    /// </summary>
    private float TakePower(Entity<CrossbowComponent> ent)
    {
        if (!_battery.TryGetBatteryComponent(ent, out var battery, out var cell) || battery.CurrentCharge <= 0f)
            return 0f;

        var charge = MathF.Min(battery.CurrentCharge, ent.Comp.ChargePerShot);
        var multiplier = 1f;

        var rigged = TryComp<RiggableComponent>(cell, out var rig) && rig.IsRigged;
        if (rigged)
            multiplier += 1f;

        if (Container.TryGetContainer(ent, ent.Comp.CrystalSlot, out var crystal) && crystal.ContainedEntities.Count > 0)
            multiplier += 1f;

        // A cell rigged with plasma explodes with the force of the charge it has, so it goes off before discharging.
        if (rigged)
            _riggable.Explode(cell.Value, battery);

        _battery.SetCharge(cell.Value, battery.CurrentCharge - charge, battery);
        return charge / ent.Comp.ChargePerShot * multiplier;
    }
}
