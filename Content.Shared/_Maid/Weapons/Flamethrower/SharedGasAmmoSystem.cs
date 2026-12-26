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
}
