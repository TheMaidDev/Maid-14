using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Shared._Maid.Weapons.Flamethrower;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.IgnitionSource;
using Robust.Server.GameObjects;
using Robust.Shared.Physics.Events;

namespace Content.Server._Maid.Weapons.Flamethrower;

public sealed class GasProjectileSystem : EntitySystem
{
    [Dependency] private readonly AtmosphereSystem _atmos = default!;
    [Dependency] private readonly TransformSystem _transform = default!;

    private const float HotspotVolume = 50f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GasProjectileComponent, StartCollideEvent>(OnCollide);
    }

    /// <summary>
    /// Gives gas to a projectile shot from the given entity. The tile of the shooter is left clean.
    /// </summary>
    public void SetGas(Entity<GasProjectileComponent?> ent, GasMixture gas, EntityUid source)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        ent.Comp.Gas = gas;
        ent.Comp.Tile = GetTile(source, Transform(source));
        ent.Comp.PreviousTile = ent.Comp.Tile;
    }

    private void OnCollide(Entity<GasProjectileComponent> ent, ref StartCollideEvent args)
    {
        if (ent.Comp.Gas is not { } gas)
            return;

        // Gas cannot be put into a wall, burst right in front of it.
        var tile = HasComp<AirtightComponent>(args.OtherEntity) ? ent.Comp.PreviousTile : ent.Comp.Tile;
        if (tile == null)
            return;

        // The projectile can touch several things at once, but there is only one portion of gas.
        ent.Comp.Gas = null;

        var environment = _atmos.GetTileMixture(tile.Value.Grid, tile.Value.Map, tile.Value.Indices, true);
        if (environment == null)
            return;

        _atmos.Merge(environment, gas);
        Ignite(ent, tile.Value);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<GasProjectileComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.Gas == null || comp.Gas.TotalMoles <= 0f)
            {
                QueueDel(uid);
                continue;
            }

            var tile = GetTile(uid, xform);
            if (comp.Tile == tile)
                continue;

            comp.PreviousTile = comp.Tile;
            comp.Tile = tile;

            var portion = comp.Gas.Remove(comp.GasPerTile);
            if (_atmos.GetTileMixture(tile.Grid, tile.Map, tile.Indices, true) is { } environment)
                _atmos.Merge(environment, portion);
        }
    }

    private void Ignite(EntityUid uid, GasProjectileTile tile)
    {
        if (tile.Grid is { } grid && TryComp<IgnitionSourceComponent>(uid, out var ignition) && ignition.Ignited)
            _atmos.HotspotExpose(grid, tile.Indices, ignition.Temperature, HotspotVolume, uid, true);
    }

    private GasProjectileTile GetTile(EntityUid uid, TransformComponent xform)
    {
        return new GasProjectileTile(xform.GridUid, xform.MapUid, _transform.GetGridOrMapTilePosition(uid, xform));
    }
}
