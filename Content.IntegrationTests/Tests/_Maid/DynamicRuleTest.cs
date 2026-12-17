using System.Linq;
using Content.Server.Antag.Components;
using Content.Server._Maid.DynamicGameMode.Rules;
using Content.Server.GameTicking;
using Content.Shared._Maid.DynamicGameMode.Rules;
using Content.Shared.GameTicking;
using Content.Shared.Preferences;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class DynamicRuleTest
{
    [Test]
    public async Task ThreeReadyPlayersCanAffordOneTraitor()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            DummyTicker = false,
            Connected = true,
            InLobby = true,
        });

        var server = pair.Server;
        var ticker = server.System<GameTicker>();
        var dynamic = server.System<DynamicRuleSystem>();

        await server.AddDummySessions(2);
        var tickRate = server.ResolveDependency<IGameTiming>().TickRate;
        await pair.RunTicksSync(tickRate * 2);
        await pair.SetAntagPreference("Traitor", true);

        await server.WaitAssertion(() =>
        {
            ticker.ToggleReadyAll(true);
            Assert.That(ticker.ReadyPlayerCount(), Is.EqualTo(3));

            var dynamicRule = ticker.AddGameRule("DynamicRule");
            dynamic.SetBudget(dynamicRule, 14f);
            ticker.StartRound();

            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            Assert.That(ticker.IsGameRuleAdded("Traitor"), Is.True);
            Assert.That(dynamic.Rules(dynamicRule), Has.Exactly(1).Items);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LateJoinersCountWhenTheyEnterTheRound()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            DummyTicker = false,
            Connected = true,
            InLobby = true,
        });

        var server = pair.Server;
        var ticker = server.System<GameTicker>();
        var dynamicRules = server.System<DynamicRuleSystem>();
        var clock = server.ResolveDependency<IGameTiming>();
        var dummies = await server.AddDummySessions(9);
        await pair.RunTicksSync(5);
        await pair.SetJobPriorities(("Passenger", JobPriority.High));

        var uid = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            ticker.SetGamePreset("Greenshift");
            ticker.ToggleReady(pair.Player!, true);
            ticker.ToggleReady(dummies[0], true);
            Assert.That(ticker.ReadyPlayerCount(), Is.EqualTo(2));

            uid = ticker.AddGameRule("DynamicRule");
            dynamicRules.SetBudget(uid, 100);
            Assert.That(dynamicRules.GetRuleBudget(uid), Is.EqualTo(14f));

            ticker.StartRound();
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            var component = server.EntMan.GetComponent<DynamicRuleComponent>(uid);
            component.NextRuleTime = clock.CurTime;
        });

        await pair.RunTicksSync(2);
        await server.WaitAssertion(() =>
        {
            var component = server.EntMan.GetComponent<DynamicRuleComponent>(uid);
            Assert.That(component.NextRuleTime - clock.CurTime, Is.LessThan(TimeSpan.FromSeconds(11)));
            Assert.That(dynamicRules.Rules(uid), Is.Empty);

            foreach (var session in dummies.AsSpan(1))
                ticker.MakeJoinGame(session, EntityUid.Invalid, "Passenger", silent: true);

            dynamicRules.SetBudget(uid, 100);
            Assert.That(dynamicRules.GetRuleBudget(uid), Is.EqualTo(15f));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TwentyTwoReadyPlayersStartWithAThreatAndThreePlayersCanJoinLater()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            DummyTicker = false,
            Connected = true,
            InLobby = true,
        });

        var server = pair.Server;
        var ticker = server.System<GameTicker>();
        var dynamicRules = server.System<DynamicRuleSystem>();
        var sessions = await server.AddDummySessions(24);
        await pair.RunTicksSync(5);
        await pair.SetJobPriorities(("Passenger", JobPriority.High));
        await pair.SetAntagPreference("Traitor", true);

        await server.WaitAssertion(() =>
        {
            ticker.SetGamePreset("Greenshift");
            ticker.ToggleReady(pair.Player!, true);
            foreach (var session in sessions.AsSpan(0, 21))
                ticker.ToggleReady(session, true);

            Assert.That(ticker.ReadyPlayerCount(), Is.EqualTo(22));

            var rule = ticker.AddGameRule("DynamicRule");
            dynamicRules.SetBudget(rule, 100);
            Assert.That(dynamicRules.GetRuleBudget(rule), Is.EqualTo(33f));

            ticker.StartRound();
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            Assert.That(ticker.IsGameRuleAdded("Traitor"), Is.True);
            Assert.That(dynamicRules.Rules(rule), Has.Exactly(1).Items);
            var traitorRule = dynamicRules.Rules(rule).Single();
            Assert.That(ticker.StartGameRule(traitorRule), Is.True);
            var selection = server.EntMan.GetComponent<AntagSelectionComponent>(traitorRule);
            Assert.That(selection.AssignedMinds, Is.Not.Empty);

            foreach (var session in sessions.AsSpan(21))
                ticker.MakeJoinGame(session, EntityUid.Invalid, "Passenger", silent: true);

            dynamicRules.SetBudget(rule, 100);
            Assert.That(dynamicRules.GetRuleBudget(rule), Is.EqualTo(37.5f));
        });

        await pair.CleanReturnAsync();
    }

}
