using System.Diagnostics.CodeAnalysis;
using Content.Server.Atmos.EntitySystems;
using Content.Shared._Maid.Weapons.Flamethrower;
using Content.Shared.Atmos.Components;
using Content.Shared.IgnitionSource;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server._Maid.Weapons.Flamethrower;

public sealed class GasAmmoSystem : SharedGasAmmoSystem
{
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly GasProjectileSystem _projectile = default!;
    [Dependency] private readonly SharedIgnitionSourceSystem _ignition = default!;
    [Dependency] private readonly GasTankSystem _tank = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    /// <summary>
    /// How often the shots are recounted, so a tank that leaks inside the gun shows the right count.
    /// </summary>
    private static readonly TimeSpan RefreshDelay = TimeSpan.FromSeconds(1);

    private TimeSpan _nextRefresh;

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

    protected override void RefreshShots(Entity<GasAmmoProviderComponent> ent)
    {
        UpdateShots(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextRefresh)
            return;

        _nextRefresh = _timing.CurTime + RefreshDelay;

        var query = EntityQueryEnumerator<GasAmmoProviderComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            UpdateShots((uid, comp));
        }
    }

    private void UpdateShots(Entity<GasAmmoProviderComponent> ent)
    {
        var shots = 0;
        var pressure = 0f;

        if (TryGetTank(ent, out var tank))
        {
            shots = (int) MathF.Ceiling(tank.Value.Comp.Air.TotalMoles / ent.Comp.GasUsage);
            pressure = tank.Value.Comp.Air.Pressure;
        }

        if (shots == ent.Comp.Shots && MathF.Abs(pressure - ent.Comp.Pressure) < 0.5f)
            return;

        ent.Comp.Shots = shots;
        ent.Comp.Pressure = pressure;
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
