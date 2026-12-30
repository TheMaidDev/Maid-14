using Content.Server.Cargo.Systems;
using Content.Server.Station.Systems;
using Content.Server._Maid.Economy;
using Content.Shared.Cargo.Components;
using Content.Shared.Paper;
using Content.Shared.Station.Components;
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

    /// <summary>
    /// The budget card and its PIN paper give access to the cargo budget of the station, not to a new empty account.
    /// </summary>
    [Test]
    public async Task BudgetCardUsesStationBudget()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();
        var bank = server.System<BankAccountSystem>();
        var cargo = server.System<CargoSystem>();
        var stations = server.System<StationSystem>();

        await server.WaitAssertion(() =>
        {
            var station = entMan.SpawnEntity(null, map.MapCoords);
            entMan.AddComponent<StationDataComponent>(station);
            var budget = entMan.AddComponent<StationBankAccountComponent>(station);
            stations.AddGridToStation(station, map.Grid);
            cargo.UpdateBankAccount((station, budget), 500, budget.PrimaryAccount);
            var balance = cargo.GetBalanceFromAccount((station, budget), budget.PrimaryAccount);
            Assert.That(balance, Is.GreaterThanOrEqualTo(500));

            var card = entMan.SpawnEntity("CommandBudgetCard", map.GridCoords);
            var paper = entMan.SpawnEntity("CommandBudgetPinPaper", map.GridCoords);
            var accountId = entMan.GetComponent<BankCardComponent>(card).AccountId;
            Assert.That(accountId, Is.Not.Null);
            Assert.That(bank.TryGetAccount(accountId!.Value, out var account));
            Assert.That(account!.BudgetStation, Is.EqualTo(station));
            Assert.That(bank.GetBalance(accountId.Value), Is.EqualTo(balance));
            Assert.That(entMan.GetComponent<PaperComponent>(paper).Content, Does.Contain(account.Pin.ToString()));

            var personal = bank.CreateAccount();
            Assert.That(bank.TryTransfer(accountId.Value, personal.AccountId, 200));
            Assert.That(personal.Balance, Is.EqualTo(200));
            Assert.That(cargo.GetBalanceFromAccount((station, budget), budget.PrimaryAccount), Is.EqualTo(balance - 200));

            entMan.DeleteEntity(card);
            entMan.DeleteEntity(paper);
            entMan.DeleteEntity(station);
        });

        await pair.CleanReturnAsync();
    }
}
