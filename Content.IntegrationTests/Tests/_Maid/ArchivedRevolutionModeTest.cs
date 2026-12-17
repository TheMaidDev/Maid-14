using System.Linq;
using Content.Server.Antag.Components;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Rules.Components;
using Content.Shared.Flash;
using Content.Shared.Flash.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Revolutionary.Components;
using Content.Shared.Storage;
using Robust.Shared.Timing;
using Content.Server.Roles.Jobs;
using Content.Server.Preferences.Managers;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Players;
using Content.Shared.Preferences;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class ArchivedRevolutionModeTest
{
    private const string TestMap = "ArchivedRevolutionTestMap";

    [TestPrototypes]
    private static readonly string MapPrototype = $$"""
        - type: gameMap
          id: {{TestMap}}
          mapName: {{TestMap}}
          mapPath: /Maps/Test/empty.yml
          minPlayers: 0
          stations:
            Empty:
              stationProto: StandardNanotrasenStation
              components:
                - type: StationNameSetup
                  mapNameTemplate: Empty
                - type: StationJobs
                  availableJobs:
                    Passenger: [-1, -1]
                    Captain: [1, 1]
        """;

    [TestCase(true, false, 3)]
    [TestCase(true, true, 1)]
    [TestCase(false, false, 0)]
    public async Task HeadRevolutionsAreBasedOnEligibleCrewAfterJobAssignment(
        bool hasCaptain, bool hasVolunteer, int expectedHeadRevs)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Dirty = true,
            DummyTicker = false,
            Connected = true,
            InLobby = true,
        });
        var server = pair.Server;
        server.CfgMan.SetCVar(CCVars.GameMap, TestMap);
        var entities = server.EntMan;
        var ticker = server.System<GameTicker>();
        var jobs = server.System<JobSystem>();
        RevolutionaryRuleComponent? revolution = null;
        var players = await server.AddDummySessions(30);
        await pair.RunTicksSync(5);
        await pair.SetJobPriorities((hasCaptain ? "Captain" : "Passenger", JobPriority.High));
        if (hasCaptain)
        {
            var preferences = server.ResolveDependency<IServerPreferencesManager>();
            foreach (var player in players.Take(6).Append(pair.Player!))
            {
                var profile = (HumanoidCharacterProfile) preferences.GetPreferences(player.UserId).SelectedCharacter;
                await server.WaitPost(() => preferences.SetProfile(player.UserId, 0, profile.WithSpecies("Human")).Wait());
            }
        }
        if (hasVolunteer)
            await pair.SetAntagPreference("HeadRev", true, players[0].UserId);

        await server.WaitAssertion(() =>
        {
            ticker.SetGamePreset("Revolutionary");
            ticker.ToggleReady(pair.Player!, true);
            foreach (var player in players)
                ticker.ToggleReady(player, true);

            Assert.That(ticker.ReadyPlayerCount(), Is.EqualTo(31));
            ticker.StartRound();
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            Assert.That(jobs.MindHasJobWithId(pair.Player!.GetMind(), "Captain"), Is.EqualTo(hasCaptain));

            var rule = ticker.GetAddedGameRules().Single(uid =>
                entities.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID ==
                (hasCaptain ? "Revolutionary" : "Traitor"));
            var selection = entities.GetComponent<AntagSelectionComponent>(rule);
            if (!hasCaptain)
            {
                Assert.That(ticker.IsGameRuleAdded("Revolutionary"), Is.False);
                Assert.That(selection.AssignedMinds, Is.Empty);
                Assert.That(ticker.StartGameRule(rule), Is.True);
                Assert.That(selection.AssignedMinds, Has.Count.EqualTo(3));
                return;
            }

            Assert.That(selection.AssignedMinds, Has.Count.EqualTo(expectedHeadRevs));
            Assert.That(selection.AssignedSessions, Does.Not.Contain(pair.Player));
            if (hasVolunteer)
                Assert.That(selection.AssignedSessions, Does.Contain(players[0]));

            revolution = entities.GetComponent<RevolutionaryRuleComponent>(rule);
            var head = selection.AssignedSessions.First().AttachedEntity!.Value;
            var inventory = server.System<InventorySystem>();
            Assert.That(inventory.TryGetSlotEntity(head, "back", out var backpack), Is.True);
            var storage = entities.GetComponent<StorageComponent>(backpack!.Value);
            var flash = storage.Container.ContainedEntities.Single(entities.HasComponent<FlashComponent>);
            var witnesses = players.Take(6).Where(player => !selection.AssignedSessions.Contains(player)).ToArray();
            var areaTarget = witnesses[0].AttachedEntity!.Value;
            var meleeTarget = witnesses[1].AttachedEntity!.Value;
            var flashSystem = server.System<SharedFlashSystem>();
            flashSystem.Flash(areaTarget, head, flash, TimeSpan.FromSeconds(4), 0.5f, melee: false);
            Assert.That(entities.HasComponent<RevolutionaryComponent>(areaTarget), Is.False);
            flashSystem.Flash(meleeTarget, head, flash, TimeSpan.FromSeconds(4), 0.5f, melee: true);
            Assert.That(entities.HasComponent<RevolutionaryComponent>(meleeTarget), Is.True);

            var timing = server.ResolveDependency<IGameTiming>();
            Assert.That(revolution.CommandCheck - timing.CurTime, Is.EqualTo(TimeSpan.FromMinutes(3)));
            var mobState = server.System<MobStateSystem>();
            if (hasVolunteer)
            {
                mobState.ChangeMobState(pair.Player!.AttachedEntity!.Value, MobState.Dead);
            }
            else
            {
                foreach (var rebel in selection.AssignedSessions)
                    mobState.ChangeMobState(rebel.AttachedEntity!.Value, MobState.Dead);
            }

            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            // The delay is checked above. Run the next victory check without simulating the waiting period.
#pragma warning disable RA0002
            revolution.CommandCheck = timing.CurTime;
#pragma warning restore RA0002
        });

        if (hasCaptain)
        {
            await pair.RunTicksSync(2);
            await server.WaitAssertion(() =>
            {
                Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.PostRound));
                Assert.That(revolution?.ArchivedOutcome, Is.EqualTo(hasVolunteer ? "rev-won" : "rev-lost"));
            });
        }

        await pair.CleanReturnAsync();
    }
}
