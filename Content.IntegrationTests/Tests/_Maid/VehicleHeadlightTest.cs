#nullable enable
using System.Linq;
using Content.Shared.Actions;
using Content.Shared.Buckle;
using Content.Shared.Light.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
///     Whoever sits on a vehicle with a headlight gets a button for it, and everyone sees the light.
/// </summary>
[TestFixture]
public sealed class VehicleHeadlightTest
{
    [Test]
    [TestCase("VehicleATV")]
    [TestCase("VehicleJanicart")]
    public async Task DriverTogglesHeadlight(string vehicleId)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var sEnt = server.EntMan;
        var cEnt = client.EntMan;
        var buckle = sEnt.System<SharedBuckleSystem>();
        var sActions = sEnt.System<SharedActionsSystem>();
        var sLight = sEnt.System<SharedPointLightSystem>();
        var cLight = cEnt.System<SharedPointLightSystem>();
        var map = await pair.CreateTestMap();

        EntityUid driver = default;
        EntityUid vehicle = default;
        await server.WaitPost(() =>
        {
            driver = sEnt.SpawnEntity("MobHuman", map.GridCoords);
            vehicle = sEnt.SpawnEntity(vehicleId, map.GridCoords);
            server.PlayerMan.SetAttachedEntity(pair.Player!, driver);
        });
        await pair.RunTicksSync(10);

        var button = sEnt.GetComponent<UnpoweredFlashlightComponent>(vehicle).ToggleActionEntity!.Value;
        bool HasButton() => sActions.GetActions(driver).Any(action => action.Owner == button);
        bool ClientHasButton() => cEnt.System<SharedActionsSystem>()
            .GetActions(pair.ToClientUid(driver))
            .Any(action => action.Owner == pair.ToClientUid(button));

        Assert.That(HasButton(), Is.False);

        await server.WaitAssertion(() => Assert.That(buckle.TryBuckle(driver, driver, vehicle)));
        await pair.RunTicksSync(10);
        Assert.Multiple(() =>
        {
            Assert.That(HasButton(), "The driver did not get the headlight button.");
            Assert.That(ClientHasButton(), "The client does not see the headlight button.");
        });

        await server.WaitPost(() => sActions.PerformAction(driver, sActions.GetActions(driver).First(a => a.Owner == button)));
        await pair.RunTicksSync(10);
        Assert.Multiple(() =>
        {
            Assert.That(sLight.TryGetLight(vehicle, out var light) && light.Enabled, "The button did not turn the headlight on.");
            Assert.That(cLight.TryGetLight(pair.ToClientUid(vehicle), out var seen) && seen.Enabled, "Clients do not see the headlight.");
        });

        await server.WaitAssertion(() => Assert.That(buckle.TryUnbuckle(driver, driver, false)));
        await pair.RunTicksSync(10);
        Assert.Multiple(() =>
        {
            Assert.That(HasButton(), Is.False, "The button stayed after getting off.");
            Assert.That(ClientHasButton(), Is.False, "The button stayed on the client after getting off.");
        });

        await server.WaitPost(() =>
        {
            server.PlayerMan.SetAttachedEntity(pair.Player!, null);
            sEnt.DeleteEntity(vehicle);
            sEnt.DeleteEntity(driver);
        });
        await pair.CleanReturnAsync();
    }
}
