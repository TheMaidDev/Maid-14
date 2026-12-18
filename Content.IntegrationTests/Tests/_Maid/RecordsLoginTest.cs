using Content.Client.CriminalRecords;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Access.Systems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.CriminalRecords;
using Content.Shared.Security;
using Robust.Server.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class RecordsLoginTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";
    private const CriminalRecordsConsoleKey Key = CriminalRecordsConsoleKey.Key;

    private async Task CheckLogin(bool signedIn)
    {
        await Server.WaitAssertion(() =>
        {
            var console = STarget!.Value;
            Assert.That(Server.System<ItemSlotsSystem>().TryGetSlot(console, "records_id", out var slot), Is.True);
            Assert.That(slot!.HasItem, Is.EqualTo(signedIn));
            Assert.That(slot.Locked, Is.True);
            Assert.That(Server.System<UserInterfaceSystem>()
                .TryGetUiState<CriminalRecordsConsoleState>(console, Key, out _), Is.False);
        });
        await Client.WaitAssertion(() =>
        {
            var window = GetWindow<CriminalRecordsConsoleWindow>();
            Assert.That(window.LoginButton.VisibleInTree, Is.EqualTo(!signedIn));
        });
    }

    [Test]
    public async Task RevokedCardEndsSession()
    {
        await SpawnTarget("ComputerCriminalRecords");
        await SpawnEntity("APCBasic", SEntMan.GetCoordinates(TargetCoords));
        await RunTicks(2);
        await Activate();
        var card = await PlaceInHands("SecurityIDCard");
        await SendBui(Key, new RecordsLoginMessage());
        await CheckLogin(true);

        await Server.WaitAssertion(() =>
            Assert.That(Server.System<SharedAccessSystem>().TrySetTags(SEntMan.GetEntity(card), []), Is.True));
        await SendBui(Key, new CriminalRecordSetStatusFilter(SecurityStatus.Wanted));
        Assert.That(IsUiOpen(Key), Is.False);
        await Server.WaitAssertion(() =>
        {
            Assert.That(HandSys.TryGetActiveItem(SPlayer, out var returned), Is.True);
            Assert.That(returned, Is.EqualTo(SEntMan.GetEntity(card)));
        });
    }

    [Test]
    public async Task OnlySecurityCardInActiveHandOpensRecords()
    {
        await SpawnTarget("ComputerCriminalRecords");
        await SpawnEntity("APCBasic", SEntMan.GetCoordinates(TargetCoords));
        await RunTicks(2);
        await Activate();
        Assert.That(IsUiOpen(Key), Is.True);
        await CheckLogin(false);
        await SendBui(Key, new RecordsLoginMessage());
        await CheckLogin(false);
        await PlaceInHands("PassengerIDCard");
        await SendBui(Key, new RecordsLoginMessage());
        await CheckLogin(false);
        await Drop();
        var card = await PlaceInHands("SecurityIDCard");
        await SendBui(Key, new RecordsLoginMessage());
        await CheckLogin(true);
        await CloseBui(Key);
        await Server.WaitAssertion(() =>
        {
            Assert.That(HandSys.TryGetActiveItem(SPlayer, out var returned), Is.True);
            Assert.That(returned, Is.EqualTo(SEntMan.GetEntity(card)));
        });
        await Activate();
        await CheckLogin(false);
    }
}
