using Content.Shared.Examine;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Shared._Maid.Weapons.Flamethrower;

public abstract class SharedGasAmmoSystem : EntitySystem
{
    [Dependency] private readonly SharedGunSystem _gun = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GasAmmoProviderComponent, TakeAmmoEvent>(OnTakeAmmo);
        SubscribeLocalEvent<GasAmmoProviderComponent, GetAmmoCountEvent>(OnGetAmmoCount);
        SubscribeLocalEvent<GasAmmoProviderComponent, ExaminedEvent>(OnExamined);
    }

    private void OnTakeAmmo(Entity<GasAmmoProviderComponent> ent, ref TakeAmmoEvent args)
    {
        // The tank can lose gas while it is inside (an open valve), so count what is really left.
        RefreshShots(ent);
        var shots = Math.Min(args.Shots, ent.Comp.Shots);

        for (var i = 0; i < shots; i++)
        {
            var projectile = Spawn(ent.Comp.Prototype, args.Coordinates);
            FillProjectile(ent, projectile);
            args.Ammo.Add((projectile, _gun.EnsureShootable(projectile)));
        }
    }

    private void OnGetAmmoCount(Entity<GasAmmoProviderComponent> ent, ref GetAmmoCountEvent args)
    {
        args.Count = ent.Comp.Shots;
        args.Capacity = ent.Comp.Shots;
    }

    private void OnExamined(Entity<GasAmmoProviderComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("comp-gas-tank-examine", ("pressure", MathF.Round(ent.Comp.Pressure))));
    }

    protected virtual void FillProjectile(Entity<GasAmmoProviderComponent> ent, EntityUid projectile)
    {
    }

    /// <summary>
    /// Recounts the shots left in the inserted tank. Only the server knows the gas in the tank.
    /// </summary>
    protected virtual void RefreshShots(Entity<GasAmmoProviderComponent> ent)
    {
    }
}
