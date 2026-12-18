using System.Linq;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.VendingMachines;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.EntitySystems;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.StationRecords;
using Content.Shared.VendingMachines;
using Robust.Shared.Audio.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class InteractionSoundTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [TestCase("Window")]
    [TestCase("WindowDirectional")]
    [TestCase("PlastitaniumWindow")]
    public async Task EmptyHandKnockPlaysOnce(string prototype)
    {
        const string sound = "/Audio/_Maid/Effects/glass_knock.ogg";
        await SpawnTarget(prototype);
        await PressKey(EngineKeyFunctions.Use);
        await RunTicks(3);
        await Server.WaitAssertion(() =>
        {
            var stream = SEntMan.EntityQuery<AudioComponent>().Single(s => s.FileName == sound);
            Assert.That(stream.ExcludedEntity, Is.EqualTo(SPlayer));
        });
        await Client.WaitAssertion(() =>
        {
            var streams = CEntMan.EntityQuery<AudioComponent>().Where(s => s.FileName == sound || s.FileName == "/Audio/Effects/glass_knock.ogg").ToList();
            Assert.That(streams, Has.Count.EqualTo(1));
            Assert.That(streams[0].FileName, Is.EqualTo(sound));
        });
    }

    private const string Vend = "/Audio/_Maid/Machines/machine_vend.ogg";
    private const string Keyboard = "/Audio/Machines/Keyboard/keyboard";
    private const string Internals = "/Audio/_Maid/Override/Effects/internals.ogg";

    private async Task CheckSound(string path, int count)
    {
        bool Matches(string file) => file.StartsWith(path, StringComparison.Ordinal);

        await RunTicks(3);
        await Server.WaitAssertion(() =>
        {
            var sounds = SEntMan.EntityQuery<AudioComponent>()
                .Where(sound => Matches(sound.FileName)).ToList();
            Assert.That(sounds, Has.Count.EqualTo(count), $"Server streams for {path}");
            Assert.That(sounds.All(sound => sound.ExcludedEntity != SPlayer), Is.True);
        });
        await Client.WaitAssertion(() =>
        {
            var streams = CEntMan.EntityQuery<AudioComponent>()
                .Count(sound => Matches(sound.FileName));
            Assert.That(streams, Is.EqualTo(count), $"Client streams for {path}");
        });
    }

    [Test]
    public async Task PaidVendReachesBuyer()
    {
        await SpawnTarget("VendingMachineSnack");
        await SpawnEntity("APCBasic", SEntMan.GetCoordinates(TargetCoords));
        await RunTicks(2);
        var uid = STarget!.Value;
        var vendor = SEntMan.GetComponent<VendingMachineComponent>(uid);
        var system = Server.System<VendingMachineSystem>();
        var entry = system.GetAllInventory(uid).First(item =>
            item.Type == InventoryType.Regular && item.Amount > 0 && system.GetPrice(item, vendor) > 0);
        var price = system.GetPrice(entry, vendor);
        var before = entry.Amount;
        await Server.WaitPost(() => vendor.Credits = price);
        await Activate();
        Assert.That(IsUiOpen(VendingMachineUiKey.Key), Is.True);
        await SendBui(VendingMachineUiKey.Key, new VendingMachineEjectMessage(InventoryType.Regular, entry.ID));
        Assert.That(vendor.Credits, Is.Zero);
        Assert.That(entry.Amount, Is.EqualTo(before - 1));
        await CheckSound(Vend, 1);
    }

    [Test]
    public async Task ConsolePlaysOnceOnEachTransition()
    {
        await SpawnTarget("ComputerStationRecords");
        await SpawnEntity("APCBasic", SEntMan.GetCoordinates(TargetCoords));
        await RunTicks(2);
        await Activate();
        Assert.That(IsUiOpen(GeneralStationRecordConsoleKey.Key), Is.True);
        await CheckSound(Keyboard, 1);
        await Activate();
        Assert.That(IsUiOpen(GeneralStationRecordConsoleKey.Key), Is.False);
        await CheckSound(Keyboard, 2);
    }

    [Test]
    public async Task TankSwitchesReachWearer()
    {
        var tank = await SpawnEntity("OxygenTank", SEntMan.GetCoordinates(PlayerCoords));
        var mask = await SpawnEntity("ClothingMaskBreath", SEntMan.GetCoordinates(PlayerCoords));
        var system = Server.System<SharedGasTankSystem>();
        var gas = SEntMan.GetComponent<GasTankComponent>(tank);
        await Server.WaitAssertion(() =>
        {
            Assert.That(HandSys.TryPickupAnyHand(SPlayer, tank), Is.True);
            var internals = SEntMan.GetComponent<InternalsComponent>(SPlayer);
            Server.System<SharedInternalsSystem>().ConnectBreathTool((SPlayer, internals), mask);
            Assert.That(system.ConnectToInternals((tank, gas), SPlayer), Is.True);
            Assert.That(system.ConnectToInternals((tank, gas), SPlayer), Is.False);
        });
        await CheckSound(Internals, 1);
        await RunTicks(STiming.TickRate * 2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(system.DisconnectFromInternals((tank, gas), SPlayer), Is.True);
            Assert.That(system.DisconnectFromInternals((tank, gas), SPlayer), Is.False);
        });
        await CheckSound(Internals, 2);
    }
}
