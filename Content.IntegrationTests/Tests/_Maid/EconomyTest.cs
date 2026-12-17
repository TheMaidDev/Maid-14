using System.Linq;
using Content.Client.UserInterface.Systems.Chat;
using Content.Server._Maid.Economy;
using Content.Server.Access.Systems;
using Content.Server.GameTicking;
using Content.Shared._Maid.CVars;
using Content.Shared.Chat;
using Content.Shared.GameTicking;
using Content.Shared.Preferences;
using Robust.Client.UserInterface;
using Robust.Shared.Localization;
using Robust.Shared.Timing;
using Content.Shared._Maid.Economy;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class EconomyTest
{
    [Test]
    public async Task BankCardsAndTransfers()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var bank = entMan.System<BankAccountSystem>();

        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var card = entMan.SpawnEntity("PassengerIDCard", map.GridCoords);
            var bankCard = entMan.EnsureComponent<BankCardComponent>(card);
            Assert.That(bankCard.AccountId, Is.Not.Null);
            Assert.That(bank.TryGetAccount(bankCard.AccountId!.Value, out _));

            var from = bank.CreateAccount(startingBalance: 100);
            var to = bank.CreateAccount();

            Assert.That(bank.TryTransfer(from.AccountId, to.AccountId, 60));
            Assert.That(from.Balance, Is.EqualTo(40));
            Assert.That(to.Balance, Is.EqualTo(60));

            // Not enough money.
            Assert.That(bank.TryTransfer(from.AccountId, to.AccountId, 60), Is.False);
            Assert.That(from.Balance, Is.EqualTo(40));

            entMan.DeleteEntity(card);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PassengerReceivesSalaryDuringRound()
    {
        const float intervalSeconds = 2f;

        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            DummyTicker = false,
            Connected = true,
            InLobby = true,
        });

        var server = pair.Server;
        var ticker = server.System<GameTicker>();
        var bank = server.System<BankAccountSystem>();
        var idCards = server.System<IdCardSystem>();
        var ticks = server.ResolveDependency<IGameTiming>().TickRate * (int) intervalSeconds;
        var accountId = 0;
        var announcement = string.Empty;
        var initialBalance = 0;

        await pair.SetJobPriorities(("Passenger", JobPriority.High));
        await server.WaitAssertion(() =>
        {
            server.CfgMan.SetCVar(MaidCVars.EconomySalaryInterval, intervalSeconds);
            ticker.SetGamePreset("Extended");
            ticker.ToggleReadyAll(true);
            ticker.StartRound();

            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            var player = pair.Player!.AttachedEntity;
            Assert.That(player, Is.Not.Null);
            Assert.That(idCards.TryFindIdCard(player!.Value, out var card));
            var bankCard = server.EntMan.GetComponent<BankCardComponent>(card.Owner);
            Assert.That(bankCard.AccountId, Is.Not.Null);
            accountId = bankCard.AccountId!.Value;
            initialBalance = bank.GetBalance(accountId);
            announcement = Loc.GetString("salary-pay-announcement");
        });

        await pair.RunTicksSync(ticks + 5);
        await server.WaitAssertion(() =>
        {
            Assert.That(bank.GetBalance(accountId), Is.EqualTo(initialBalance + 100));
        });

        await pair.Client.WaitAssertion(() =>
        {
            var ui = pair.Client.ResolveDependency<IUserInterfaceManager>();
            var chat = ui.GetUIController<ChatUIController>();
            Assert.That(chat.History.Any(entry =>
                entry.Msg.Channel == ChatChannel.Radio && entry.Msg.Message == announcement), Is.True);
        });

        await pair.CleanReturnAsync();
    }
}
