using System.Linq;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.GameTicking;
using Content.Shared.GameTicking;
using Content.Shared.Preferences;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class ArchivedNukeopsModeTest
{
    [Test]
    public async Task ThirtyConnectedPlayersFillThreeSlotsFromTheReadyCrew()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            DummyTicker = false,
            Connected = true,
            InLobby = true,
        });
        var server = pair.Server;
        var entities = server.EntMan;
        var ticker = server.System<GameTicker>();
        var antags = server.System<AntagSelectionSystem>();
        var players = await server.AddDummySessions(29);
        await pair.RunTicksSync(5);
        await pair.SetJobPriorities(("Passenger", JobPriority.High));

        await server.WaitAssertion(() =>
        {
            ticker.SetGamePreset("Nukeops");
            ticker.ToggleReady(pair.Player!, true);
            foreach (var player in players.AsSpan(0, 19))
                ticker.ToggleReady(player, true);

            Assert.That(ticker.ReadyPlayerCount(), Is.EqualTo(20));
            ticker.StartRound();
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            var rule = ticker.GetAddedGameRules().Single(uid =>
                entities.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == "Nukeops");
            var selection = entities.GetComponent<AntagSelectionComponent>(rule);

            Assert.That(selection.AssignedMinds, Has.Count.EqualTo(3));
            Assert.That(selection.AssignedSessions, Has.Count.EqualTo(3));
            Assert.That(selection.AssignedSessions.Intersect(players.Skip(19)), Is.Empty);
            foreach (var definition in selection.Definitions)
                Assert.That(selection.PreSelectedSessions[definition], Has.Count.EqualTo(1));

            Assert.That(antags.GetTargetAntagCount((rule, selection), 20), Is.EqualTo(2));
            Assert.That(antags.GetTargetAntagCount((rule, selection), 60), Is.EqualTo(5));
        });

        await pair.CleanReturnAsync();
    }
}
