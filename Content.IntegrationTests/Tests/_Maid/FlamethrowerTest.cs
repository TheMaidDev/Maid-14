#nullable enable
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared._Maid.Weapons.Flamethrower;
using Content.Shared.Atmos;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class FlamethrowerTest : InteractionTest
{
    private EntityUid _flamethrower;

    private async Task Prepare()
    {
        for (var x = -1; x <= 6; x++)
        {
            await SetTile(Plating, SEntMan.GetNetCoordinates(At(x)), MapData.Grid);
        }

        await AddGravity();
        await AddAtmosphere();

        // A closed corridor, so that the gas stays inside.
        for (var x = -1; x <= 6; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                if (y == 0 && x is > -1 and < 6)
                    continue;

                var coords = new EntityCoordinates(MapData.Grid, x + 0.5f, y + 0.5f);
                await SetTile(Plating, SEntMan.GetNetCoordinates(coords), MapData.Grid);
                await SpawnEntity("WallSolid", coords);
            }
        }

        await RunSeconds(1);
        await Server.WaitPost(() =>
        {
            var atmos = SEntMan.System<AtmosphereSystem>();
            for (var x = 0; x < 6; x++)
            {
                var air = atmos.GetTileMixture(MapData.Grid.Owner, MapData.MapUid, new Vector2i(x, 0), true)!;
                air.SetMoles(Gas.Oxygen, Atmospherics.OxygenMolesStandard);
                air.SetMoles(Gas.Nitrogen, Atmospherics.NitrogenMolesStandard);
                air.Temperature = Atmospherics.T20C;
            }
        });

        _flamethrower = ToServer(await SpawnTarget("WeaponFlamethrower"));
    }

    private EntityCoordinates At(int x)
    {
        return new EntityCoordinates(MapData.Grid, x + 0.5f, 0.5f);
    }

    private float PlasmaAt(int x)
    {
        var atmos = SEntMan.System<AtmosphereSystem>();
        return atmos.GetTileMixture(MapData.Grid.Owner, MapData.MapUid, new Vector2i(x, 0))?.GetMoles(Gas.Plasma) ?? 0f;
    }

    private async Task Shoot()
    {
        await Server.WaitPost(() =>
        {
            var gun = SEntMan.GetComponent<GunComponent>(_flamethrower);
            SEntMan.System<GunSystem>().AttemptShoot(SPlayer, _flamethrower, gun, At(5));
        });
    }

    [Test]
    public async Task ColdShotLeavesPlasma()
    {
        await Prepare();
        var ammo = SEntMan.GetComponent<GasAmmoProviderComponent>(_flamethrower);
        Assert.That(ammo.Shots, Is.Zero);

        await InteractUsing("PlasmaTankFilled");
        Assert.That(ammo.Shots, Is.EqualTo(4));

        await Pickup(SEntMan.GetNetEntity(_flamethrower));
        await RunSeconds(1);
        await Shoot();
        Assert.That(ammo.Shots, Is.EqualTo(3));
        await RunSeconds(0.5f);

        var total = 0f;
        for (var x = 0; x < 6; x++)
        {
            total += PlasmaAt(x);
        }

        Assert.Multiple(() =>
        {
            // One shot carries 0.5208 * 9 moles.
            Assert.That(total, Is.InRange(1f, 4.7f));
            Assert.That(SEntMan.EntityQuery<GasProjectileComponent>(), Is.Empty);
        });

        for (var i = 0; i < 3; i++)
        {
            await RunSeconds(0.6f);
            await Shoot();
        }

        Assert.That(ammo.Shots, Is.Zero);
        await RunTicks(5);
        Assert.That(CEntMan.GetComponent<GasAmmoProviderComponent>(ToClient(_flamethrower)).Shots, Is.Zero);
    }

    [Test]
    public async Task LitShotBurns()
    {
        await Prepare();
        await InteractUsing("PlasmaTankFilled");
        await Pickup(SEntMan.GetNetEntity(_flamethrower));
        await RunSeconds(1);
        await Server.WaitPost(() => Assert.That(ItemToggleSys.TryActivate(_flamethrower, SPlayer)));
        await RunTicks(5);

        var burning = false;
        for (var i = 0; i < 4; i++)
        {
            await Shoot();
            for (var t = 0; t < 20; t++)
            {
                await RunTicks(1);
                foreach (var tile in SEntMan.GetComponent<GridAtmosphereComponent>(MapData.Grid).HotspotTiles)
                {
                    burning |= tile.Hotspot.Valid;
                }
            }
        }

        Assert.That(burning);
    }

    [Test]
    public async Task OnlyPlasmaTankFits()
    {
        await Prepare();
        await InteractUsing("OxygenTankFilled");
        Assert.That(SEntMan.GetComponent<GasAmmoProviderComponent>(_flamethrower).Shots, Is.Zero);
        Assert.That(HandSys.GetActiveItem((SPlayer, Hands)), Is.Not.Null);
    }
}
