using System.Linq;
using Content.Server._Maid.Pirates;
using Content.Server.Antag.Components;
using Content.Server.Cargo.Systems;
using Content.Server.GameTicking;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Mind;
using Content.Shared.Preferences;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class RoundstartPiratesTest
{
    [Test]
    public async Task ReadyCrewSpawnsOnShuttleAndRecoversValuableCargo()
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
        var pricing = server.System<PricingSystem>();
        var dummies = await server.AddDummySessions(25);
        await pair.RunTicksSync(5);
        await pair.SetJobPriorities(("Passenger", JobPriority.High));

        await server.WaitAssertion(() =>
        {
            ticker.SetGamePreset("Pirates");
            ticker.ToggleReady(pair.Player!, true);
            foreach (var player in dummies.AsSpan(0, 24))
                ticker.ToggleReady(player, true);

            Assert.That(ticker.ReadyPlayerCount(), Is.EqualTo(25));
            ticker.StartRound();
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));

            var rule = ticker.GetActiveGameRules().Single(server.EntMan.HasComponent<RoundstartPiratesComponent>);
            var pirates = server.EntMan.GetComponent<RoundstartPiratesComponent>(rule);
            var crew = server.EntMan.GetComponent<AntagSelectionComponent>(rule);
            Assert.That(server.EntMan.GetComponent<GameRuleComponent>(rule).MinPlayers, Is.EqualTo(25));
            Assert.That(pirates.Shuttle, Is.Not.Null);
            Assert.That(pirates.InitialValue, Is.GreaterThan(0));
            Assert.That(crew.AssignedMinds, Has.Count.EqualTo(5));
            Assert.That(crew.AssignedSessions, Does.Not.Contain(dummies[^1]));

            var shuttle = pirates.Shuttle!.Value;
            Assert.That(server.EntMan.GetComponent<TransformComponent>(shuttle).MapID, Is.EqualTo(ticker.DefaultMap));
            foreach (var (mind, _) in crew.AssignedMinds)
            {
                var body = server.EntMan.GetComponent<MindComponent>(mind).OwnedEntity!.Value;
                Assert.That(server.EntMan.GetComponent<TransformComponent>(body).GridUid, Is.EqualTo(shuttle));
            }

            var stationCrew = dummies.Take(24).Append(pair.Player!).Except(crew.AssignedSessions);
            foreach (var player in stationCrew)
            {
                Assert.That(player.AttachedEntity, Is.Not.Null);
                Assert.That(server.EntMan.GetComponent<TransformComponent>(player.AttachedEntity!.Value).GridUid,
                    Is.Not.EqualTo(shuttle));
            }

            var position = pirates.SpawnPoints[0];
            var gold = server.EntMan.SpawnAtPosition("IngotGold1", position);
            Assert.That(server.EntMan.GetComponent<TransformComponent>(gold).GridUid, Is.EqualTo(shuttle));
            var goldPrice = pricing.GetPrice(gold);
            Assert.That(goldPrice, Is.GreaterThan(0));

            var score = new RoundEndTextAppendEvent();
            server.EntMan.EventBus.RaiseEvent(EventSource.Local, score);
            Assert.That(score.Text, Does.Contain(Loc.GetString("pirates-final-score", ("score", $"{goldPrice:F2}"))));
            Assert.That(score.Text, Does.Contain(Loc.GetString("pirates-stolen-item-entry",
                ("entity", gold), ("credits", $"{goldPrice:F2}"))));
        });

        await pair.CleanReturnAsync();
    }
}

