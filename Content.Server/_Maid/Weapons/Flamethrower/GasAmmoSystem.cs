using System.Diagnostics.CodeAnalysis;
using Content.Server.Atmos.EntitySystems;
using Content.Shared._Maid.Weapons.Flamethrower;
using Content.Shared.Atmos.Components;
using Content.Shared.IgnitionSource;
using Robust.Shared.Containers;

namespace Content.Server._Maid.Weapons.Flamethrower;

public sealed class GasAmmoSystem : SharedGasAmmoSystem
{
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly GasProjectileSystem _projectile = default!;
    [Dependency] private readonly SharedIgnitionSourceSystem _ignition = default!;
    [Dependency] private readonly GasTankSystem _tank = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GasAmmoProviderComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<GasAmmoProviderComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<GasAmmoProviderComponent, EntRemovedFromContainerMessage>(OnRemoved);
    }

    private void OnMapInit(Entity<GasAmmoProviderComponent> ent, ref MapInitEvent args)
    {
        UpdateShots(ent);
    }

    private void OnInserted(Entity<GasAmmoProviderComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.TankSlot)
            UpdateShots(ent);
    }

    private void OnRemoved(Entity<GasAmmoProviderComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.TankSlot && !TerminatingOrDeleted(ent))
            UpdateShots(ent);
    }

    protected override void FillProjectile(Entity<GasAmmoProviderComponent> ent, EntityUid projectile)
    {
        if (!TryGetTank(ent, out var tank))
            return;

        if (_tank.RemoveAir(tank.Value, ent.Comp.GasUsage) is { } gas)
        {
            gas.Multiply(ent.Comp.GasMultiplier);
            _projectile.SetGas(projectile, gas, ent);
        }

        // Only a burning nozzle sets the gas on fire.
        if (TryComp<IgnitionSourceComponent>(ent, out var nozzle))
            _ignition.SetIgnited(projectile, nozzle.Ignited);

        UpdateShots(ent);
    }

    private void UpdateShots(Entity<GasAmmoProviderComponent> ent)
    {
        ent.Comp.Shots = 0;
        ent.Comp.Pressure = 0f;

        if (TryGetTank(ent, out var tank))
        {
            ent.Comp.Shots = (int) MathF.Ceiling(tank.Value.Comp.Air.TotalMoles / ent.Comp.GasUsage);
            ent.Comp.Pressure = tank.Value.Comp.Air.Pressure;
        }

        Dirty(ent);
    }

    private bool TryGetTank(Entity<GasAmmoProviderComponent> ent, [NotNullWhen(true)] out Entity<GasTankComponent>? tank)
    {
        tank = null;
        if (!_container.TryGetContainer(ent, ent.Comp.TankSlot, out var container)
            || container is not ContainerSlot { ContainedEntity: { } uid }
            || !TryComp<GasTankComponent>(uid, out var comp))
        {
            return false;
        }

        tank = (uid, comp);
        return true;
    }
}
