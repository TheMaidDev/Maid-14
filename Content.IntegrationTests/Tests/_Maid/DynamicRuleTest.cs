using System.Linq;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Shared.CCVar;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.GameTicking.Components;
using Robust.Shared.Random;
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
    public async Task TraitorQuotaUsesTheCrewBeforeFiltering()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true, DummyTicker = false, Connected = true, InLobby = true,
        });
        var server = pair.Server;
        var sessions = await server.AddDummySessions(25);
        await pair.RunTicksSync(5);
        await server.WaitAssertion(() =>
        {
            var antags = server.System<AntagSelectionSystem>();
            foreach (var ready in new[] { 19, 20, 21, 25 })
            {
                var rule = server.System<GameTicker>().AddGameRule("Traitor");
                var selection = server.EntMan.GetComponent<AntagSelectionComponent>(rule);
                selection.RoundstartCandidates = sessions.Take(ready).ToArray();
                var remaining = selection.RoundstartCandidates.Skip(1).ToList();
                antags.ChooseAntags((rule, selection), remaining);
                var chosen = selection.PreSelectedSessions.Values.SelectMany(set => set).ToArray();
                Assert.That(chosen, Has.Length.EqualTo(ready / 10));
                Assert.That(chosen, Does.Not.Contain(sessions[0]));
            }
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(20, 121)]
    [TestCase(22, 275)]
    [TestCase(25, 893)]
    public async Task NaturalPresetHandlesLateJoiners(int ready, int seed)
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
        var sessions = await server.AddDummySessions(ready + 2);
        await pair.RunTicksSync(5);
        await pair.SetJobPriorities(("Passenger", JobPriority.High));
        await pair.SetAntagPreference("Traitor", true);

        await server.WaitAssertion(() =>
        {
            server.ResolveDependency<IRobustRandom>().SetSeed(seed);
            ticker.SetGamePreset("Dynamic");
            ticker.ToggleReady(pair.Player!, true);
            foreach (var session in sessions.AsSpan(0, ready - 1))
                ticker.ToggleReady(session, true);

            Assert.That(ticker.ReadyPlayerCount(), Is.EqualTo(ready));
            ticker.StartRound();
            var rule = dynamicRules.GetDynamicRules().Single();
            var chosen = dynamicRules.Rules(rule).ToArray();
            Assert.That(chosen, Is.Not.Empty);
            foreach (var session in sessions.AsSpan(ready - 1))
                ticker.MakeJoinGame(session, EntityUid.Invalid, "Passenger", silent: true);

            // Only advance queued deadlines. Let the normal ticker handle assignment.
            foreach (var threat in ticker.GetAddedGameRules().ToArray())
            {
                if (server.EntMan.TryGetComponent<DelayedStartRuleComponent>(threat, out var delayed))
                    delayed.RuleStartTime = server.ResolveDependency<IGameTiming>().CurTime;
            }
        });

        await pair.RunTicksSync(4);
        await server.WaitAssertion(() =>
        {
            var active = ticker.GetActiveGameRules().Where(server.EntMan.HasComponent<AntagSelectionComponent>);
            Assert.That(active.Any(uid => server.EntMan.GetComponent<AntagSelectionComponent>(uid).AssignedMinds.Count > 0),
                Is.True, $"No assignment at {ready} ready, seed {seed}");
            foreach (var session in sessions.Skip(ready - 1))
                Assert.That(session.AttachedEntity, Is.Not.Null);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FailedSleeperRollPreservesBudgetAndAcceptsFallbackPreference()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true, DummyTicker = false, Connected = true, InLobby = true,
        });
        var server = pair.Server;
        var ticker = server.System<GameTicker>();
        var dynamic = server.System<DynamicRuleSystem>();
        var others = await server.AddDummySessions(2);
        await pair.RunTicksSync(5);
        await pair.SetJobPriorities(("Passenger", JobPriority.High));
        foreach (var session in others.Append(pair.Player!))
        {
            await pair.SetAntagPreference("Traitor", false, session.UserId);
            await pair.SetAntagPreference("TraitorSleeper", false, session.UserId);
        }

        var rule = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            ticker.SetGamePreset("Greenshift");
            ticker.ToggleReadyAll(true);
            ticker.StartRound();
            var id = ticker.AddGameRule("DynamicRule");
            rule = id;
            var comp = server.EntMan.GetComponent<DynamicRuleComponent>(id);
            comp.Table = new EntSelector { Id = "SleeperAgents" };
            dynamic.SetBudget(id, 14);
            Assert.That(dynamic.ExecuteNow(id), Is.Empty);
            Assert.That(comp.SpawnedRules, Is.Empty);
            Assert.That(dynamic.GetRuleBudget(id), Is.EqualTo(14));
        });

        await pair.SetAntagPreference("Traitor", true);
        await server.WaitAssertion(() =>
        {
            var sleeper = dynamic.ExecuteNow(rule).Single();
            var selection = server.EntMan.GetComponent<AntagSelectionComponent>(sleeper);
            Assert.That(selection.AssignedSessions, Does.Contain(pair.Player));
            Assert.That(dynamic.GetRuleBudget(rule), Is.InRange(4f, 4.1f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FallbackRespectsRoleTimersAndBans()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true, DummyTicker = false, Connected = true, InLobby = true,
        });
        var server = pair.Server;
        await pair.RunTicksSync(5);
        await pair.SetAntagPreference("NukeopsCommander", false);
        await server.WaitAssertion(() =>
        {
            var antags = server.System<AntagSelectionSystem>();
            var rule = server.System<GameTicker>().AddGameRule("Nukeops");
            var selection = server.EntMan.GetComponent<AntagSelectionComponent>(rule);
            var def = selection.Definitions[0];
            Assert.That(AntagSelectionSystem.HasAntagBan(new() { "Job:AntagRole" }, def), Is.True);
            Assert.That(AntagSelectionSystem.HasAntagBan(new() { "Antag:NukeopsCommander" }, def), Is.True);
            Assert.That(AntagSelectionSystem.HasAntagBan(new() { "Job:Captain" }, def), Is.False);
            Assert.That(antags.GetPlayerPool((rule, selection), new[] { pair.Player! }, def).Count, Is.EqualTo(1));
            server.CfgMan.SetCVar(CCVars.GameRoleTimers, true);
            Assert.That(antags.GetPlayerPool((rule, selection), new[] { pair.Player! }, def).Count, Is.Zero);
            Assert.That(antags.TryMakeAntag((rule, selection), pair.Player!, def, checkPref: false), Is.False);
        });
        await pair.CleanReturnAsync();
    }
}
