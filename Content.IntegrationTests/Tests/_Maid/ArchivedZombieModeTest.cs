using System.Linq;
using Content.Server.Antag.Components;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Rules.Components;
using Content.Server.Zombies;
using Content.Server.Preferences.Managers;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Mind;
using Content.Shared.Preferences;
using Content.Shared.Zombies;
using Robust.Shared.GameObjects;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class ArchivedZombieModeTest
{
    [TestCase(false, 3)]
    [TestCase(true, 2)]
    public async Task InitialInfectedCountUsesEligibleCrewAfterArchivedDelay(bool immunePlayer, int expectedInfected)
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
        var timing = server.ResolveDependency<IGameTiming>();
        var players = await server.AddDummySessions(30);
        await pair.RunTicksSync(5);
        var preferences = server.ResolveDependency<IServerPreferencesManager>();
        foreach (var player in players.Take(29).Append(pair.Player!))
        {
            var profile = (HumanoidCharacterProfile) preferences.GetPreferences(player.UserId).SelectedCharacter;
            await server.WaitPost(() => preferences.SetProfile(player.UserId, 0, profile.WithSpecies("Human")).Wait());
            await pair.SetJobPriorities(player.UserId, ("Passenger", JobPriority.High));
        }

        await server.WaitAssertion(() =>
        {
            ticker.SetGamePreset("Zombie");
            ticker.ToggleReady(pair.Player!, true);
            foreach (var player in players.AsSpan(0, 29))
                ticker.ToggleReady(player, true);

            Assert.That(ticker.ReadyPlayerCount(), Is.EqualTo(30));
            ticker.StartRound();
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            var rule = ticker.GetAddedGameRules().Single(uid =>
                entities.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == "Zombie");

            var delayed = entities.GetComponent<DelayedStartRuleComponent>(rule);
            Assert.That(delayed.RuleStartTime - timing.CurTime,
                Is.InRange(TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(15)));
            Assert.That(entities.EntityQuery<PendingZombieComponent>(), Is.Empty);
            if (immunePlayer)
                entities.EnsureComponent<ZombieImmuneComponent>(players[0].AttachedEntity!.Value);

            Assert.That(ticker.StartGameRule(rule), Is.True);
            var selection = entities.GetComponent<AntagSelectionComponent>(rule);
            Assert.That(selection.AssignedMinds, Has.Count.EqualTo(expectedInfected));
            Assert.That(selection.AssignedSessions, Does.Not.Contain(players[^1]));
            Assert.That(entities.GetComponent<ZombieRuleComponent>(rule).ZombieShuttleCallPercentage, Is.EqualTo(0.5f));

            foreach (var (mind, _) in selection.AssignedMinds)
            {
                var ownedEntity = entities.GetComponent<MindComponent>(mind).OwnedEntity!.Value;
                var pending = entities.GetComponent<PendingZombieComponent>(ownedEntity);
                Assert.That(pending.GracePeriod, Is.InRange(TimeSpan.FromMinutes(12.5), TimeSpan.FromMinutes(15)));
                Assert.That(pending.InfectionWarningChance, Is.EqualTo(0.0166f));
            }
        });

        await pair.CleanReturnAsync();
    }
}
