using System.Linq;
using System.Numerics;
using Content.Server._Maid.BloodCult;
using Content.Server.Antag.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Presets;
using Content.Server.Preferences.Managers;
using Content.Shared._Maid.BloodCult;
using Content.Shared.Atmos;
using Content.Shared.Body.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Tag;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Players;
using Content.Shared.Preferences;
using Content.Shared.Random;
using Content.Shared.Storage;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class BloodCultRoundstartTest
{
    private const string TestSecretWeights = "BloodCultOnly";

    [TestPrototypes]
    private static readonly string TestWeights = $$"""
        - type: weightedRandom
          id: {{TestSecretWeights}}
          weights:
            Cult: 1
        """;

    [Test]
    public async Task CultConvertsCrewOffersItsTargetAndCompletesTheRitual()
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
        var inventory = server.System<InventorySystem>();
        var players = await server.AddDummySessions(20);
        await pair.RunTicksSync(5);
        var preferences = server.ResolveDependency<IServerPreferencesManager>();
        foreach (var player in players.Take(19).Append(pair.Player!))
        {
            var profile = (HumanoidCharacterProfile) preferences.GetPreferences(player.UserId).SelectedCharacter;
            await server.WaitPost(() => preferences.SetProfile(player.UserId, 0, profile.WithSpecies("Human")).Wait());
        }

        await pair.SetJobPriorities(("Passenger", JobPriority.High));
        await pair.SetAntagPreference("Cultist", true);

        await server.WaitAssertion(() =>
        {
            var weights = server.ProtoMan.Index<WeightedRandomPrototype>("Secret");
            Assert.That(weights.Weights["Cult"], Is.EqualTo(0.15f));
            Assert.That(server.ProtoMan.Index<GamePresetPrototype>("Cult").ShowInVote, Is.True);
            server.CfgMan.SetCVar(CCVars.SecretWeightPrototype, TestSecretWeights);
            ticker.SetGamePreset("Secret");
            ticker.ToggleReady(pair.Player!, true);
            foreach (var player in players.AsSpan(0, 19))
                ticker.ToggleReady(player, true);

            Assert.That(ticker.ReadyPlayerCount(), Is.EqualTo(20));
            ticker.StartRound();
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));

            var rule = ticker.GetActiveGameRules().Single(entities.HasComponent<BloodCultRuleComponent>);
            var cult = entities.GetComponent<BloodCultRuleComponent>(rule);
            var selection = entities.GetComponent<AntagSelectionComponent>(rule);
            Assert.That(selection.AssignedMinds, Has.Count.EqualTo(2));
            Assert.That(selection.AssignedSessions, Does.Contain(pair.Player));
            Assert.That(selection.AssignedSessions, Does.Not.Contain(players[^1]));
            Assert.That(players.Take(19).Select(player => player.GetMind()), Does.Contain(cult.TargetMind));
            Assert.That(selection.AssignedMinds.Select(member => member.Item1), Does.Not.Contain(cult.TargetMind));

            foreach (var (mind, _) in selection.AssignedMinds)
            {
                var body = entities.GetComponent<MindComponent>(mind).OwnedEntity!.Value;
                Assert.That(entities.HasComponent<BloodCultistComponent>(body), Is.True);
                Assert.That(inventory.TryGetSlotEntity(body, "back", out var backpack), Is.True);
                var storage = entities.GetComponent<StorageComponent>(backpack!.Value);
                var items = storage.Container.ContainedEntities
                    .Select(item => entities.GetComponent<MetaDataComponent>(item).EntityPrototype?.ID)
                    .ToList();

                Assert.That(items, Does.Contain("RitualDagger"));
                Assert.That(items, Does.Contain("CultRunicMetal20"));
            }
        });

        var map = await pair.CreateTestMap(tile: "CultFloor");
        await server.WaitPost(() =>
        {
            // The open test grid needs breathable air for the duration of the final ritual.
            var air = new GasMixture(Atmospherics.CellVolume) { Temperature = Atmospherics.T20C };
            air.SetMoles(Gas.Oxygen, Atmospherics.MolesCellStandard * Atmospherics.OxygenStandard);
            air.SetMoles(Gas.Nitrogen, Atmospherics.MolesCellStandard * Atmospherics.NitrogenStandard);
            server.System<AtmosphereSystem>().SetMapAtmosphere(map.MapUid, space: false, air);
        });

        var transform = server.System<SharedTransformSystem>();
        var tickRate = server.ResolveDependency<IGameTiming>().TickRate;
        var center = new EntityCoordinates(map.Grid, new Vector2(0.5f, 0.5f));
        var invocationPosition = new EntityCoordinates(map.Grid, new Vector2(0.05f, 0.5f));
        var ritual = EntityUid.Invalid;
        BloodCultRuleComponent cult = default!;
        AntagSelectionComponent selection = default!;
        await server.WaitAssertion(() =>
        {
            var rule = ticker.GetActiveGameRules().Single(entities.HasComponent<BloodCultRuleComponent>);
            cult = entities.GetComponent<BloodCultRuleComponent>(rule);
            selection = entities.GetComponent<AntagSelectionComponent>(rule);
            var user = pair.Player!.AttachedEntity!.Value;
            var ally = selection.AssignedSessions.Single(player => player != pair.Player).AttachedEntity!.Value;
            var target = entities.GetComponent<MindComponent>(cult.TargetMind!.Value).OwnedEntity!.Value;
            var candidates = players.Take(19).Where(player =>
                player.GetMind() != cult.TargetMind && !selection.AssignedSessions.Contains(player)).ToArray();
            var recruit = candidates[0].AttachedEntity!.Value;

            var offering = entities.SpawnAtPosition("OfferingRune", center);

            transform.SetCoordinates(user, invocationPosition);
            transform.SetCoordinates(recruit, center);

            Invoke(user, offering);
            Assert.That(entities.HasComponent<BloodCultistComponent>(recruit), Is.False);

            transform.SetCoordinates(ally, new EntityCoordinates(map.Grid, new Vector2(0.95f, 0.5f)));
            Invoke(user, offering);
            Assert.That(entities.HasComponent<BloodCultistComponent>(recruit), Is.True);
            Assert.That(selection.AssignedMinds, Has.Count.EqualTo(3));

            var call = entities.SpawnAtPosition("SummoningRune", center);
            var calling = server.System<CultCallRuneSystem>();
            var remote = new EntityCoordinates(map.MapUid, new Vector2(3f, 3f));
            transform.SetCoordinates(recruit, remote);
            transform.SetCoordinates(ally, remote);
            Assert.That(calling.TrySummon(user, call, recruit), Is.False);

            transform.SetCoordinates(ally, new EntityCoordinates(map.Grid, new Vector2(0.95f, 0.5f)));
            Assert.That(calling.TrySummon(user, call, target), Is.False);
            Invoke(user, call);
            var ui = server.System<SharedUserInterfaceSystem>();
            Assert.That(ui.TryGetUiState<CultRuneSummonState>(call, CultRuneUiKey.Summon, out var options), Is.True);
            Assert.That(options!.Targets.Select(option => option.Entity),
                Is.EqualTo(new[] { entities.GetNetEntity(recruit) }));
            Assert.That(calling.TrySummon(user, call, recruit), Is.True);
            Assert.That(transform.GetMapCoordinates(recruit), Is.EqualTo(transform.GetMapCoordinates(call)));

            transform.SetCoordinates(target, center);
            Invoke(user, offering);
            Assert.That(cult.TargetOffered, Is.True);
            Assert.That(cult.RevivalCharges, Is.EqualTo(4));

            var revival = entities.SpawnAtPosition("ReviveRune", center);
            var mobState = server.System<MobStateSystem>();
            transform.SetCoordinates(ally, center);
            mobState.ChangeMobState(ally, MobState.Critical);
            Assert.That(mobState.IsCritical(ally), Is.True);
            Invoke(user, revival);
            Assert.That(mobState.IsAlive(ally), Is.True);
            Assert.That(cult.RevivalCharges, Is.EqualTo(3));
            Invoke(user, revival);
            Assert.That(cult.RevivalCharges, Is.EqualTo(3));

            var hands = server.System<SharedHandsSystem>();
            var dagger = entities.SpawnAtPosition("RitualDagger", center);
            Assert.That(hands.TryPickupAnyHand(user, dagger), Is.True);
            var tags = server.System<TagSystem>();
            Robust.Shared.Prototypes.ProtoId<TagPrototype> instant = "InstantDoAfters";
            tags.AddTag(user, instant);
            Assert.That(server.System<CultRuneScribingSystem>().TryDraw(user, dagger, "ApocalypseRune", null), Is.True);
            tags.RemoveTag(user, instant);
            ritual = entities.EntityQuery<CultSummoningRuneComponent>().Single().Owner;
            Invoke(user, ritual);
            Assert.That(cult.SummoningRune, Is.Null);

            // Exhaust every charge and confirm an ordinary sacrifice permits one more revival.
            for (var i = 0; i < 3; i++)
            {
                mobState.ChangeMobState(ally, MobState.Critical);
                Invoke(user, revival);
                Assert.That(mobState.IsAlive(ally), Is.True);
            }

            mobState.ChangeMobState(ally, MobState.Critical);
            Invoke(user, revival);
            Assert.That(mobState.IsCritical(ally), Is.True);
            Assert.That(cult.RevivalCharges, Is.Zero);

            var sacrifice = candidates[10];
            var corpse = sacrifice.AttachedEntity!.Value;
            var soul = sacrifice.GetMind()!.Value;
            transform.SetCoordinates(corpse, center);
            mobState.ChangeMobState(corpse, MobState.Dead);
            Invoke(user, offering);
            Assert.That(cult.RevivalCharges, Is.EqualTo(1));
            var shard = entities.GetComponent<MindComponent>(soul).OwnedEntity!.Value;
            Assert.That(entities.HasComponent<CultSoulShardComponent>(shard), Is.True);
            Invoke(user, revival);
            Assert.That(mobState.IsAlive(ally), Is.True);
            Assert.That(cult.RevivalCharges, Is.Zero);

            var boil = entities.SpawnAtPosition("BloodBoilRune", center);
            var blood = server.System<SharedBloodstreamSystem>();
            var before = blood.GetBloodLevelPercentage(user);
            Invoke(user, boil);
            Assert.That(blood.GetBloodLevelPercentage(user), Is.EqualTo(before));
            var dummy = entities.SpawnAtPosition("MobHuman", remote);
            Invoke(user, boil);
            Assert.That(blood.GetBloodLevelPercentage(user), Is.LessThan(before));
            var bolts = entities.EntityQuery<CultBloodBoltComponent>().ToList();
            Assert.That(bolts, Has.Count.EqualTo(9));
            foreach (var bolt in bolts)
                entities.DeleteEntity(bolt.Owner);
            entities.DeleteEntity(dummy);

            var ringPosition = new EntityCoordinates(map.Grid, new Vector2(0.5f, 0.9f));
            transform.SetCoordinates(recruit, ringPosition);
            foreach (var candidate in candidates.Skip(1).Take(7))
            {
                var body = candidate.AttachedEntity!.Value;
                transform.SetCoordinates(body, center);
                Invoke(user, offering);
                transform.SetCoordinates(body, ringPosition);
            }

            Assert.That(selection.AssignedMinds, Has.Count.EqualTo(10));
            var rules = server.System<BloodCultRuleSystem>();
            Assert.That(rules.CanSummon((rule, cult)), Is.False);
            var altar = entities.SpawnAtPosition("CultBloodAltar", center);
            Invoke(user, altar);
            var shell = entities.EntityQuery<CultConstructShellComponent>().Single().Owner;
            Assert.That(hands.TryPickupAnyHand(user, shard), Is.True);
            var insert = new InteractUsingEvent(user, shard, shell, center);
            entities.EventBus.RaiseLocalEvent(shell, insert);
            Assert.That(insert.Handled, Is.True);
            var constructs = server.System<CultConstructSystem>();
            Assert.That(constructs.TryCreate(shell, user, "WraithConstruct"), Is.False);
            Assert.That(constructs.TryCreate(shell, shard, "Narsie"), Is.False);
            Assert.That(constructs.TryCreate(shell, shard, "WraithConstruct"), Is.True);
            Assert.That(constructs.TryCreate(shell, shard, "WraithConstruct"), Is.False);
            var construct = entities.GetComponent<MindComponent>(soul).OwnedEntity!.Value;
            Assert.That(entities.HasComponent<CultConstructComponent>(construct), Is.True);
            Assert.That(rules.CanSummon((rule, cult)), Is.True);
            transform.SetCoordinates(construct, remote);
            entities.DeleteEntity(altar);
            Invoke(user, ritual);
            Assert.That(cult.SummoningRune, Is.EqualTo(ritual));
            transform.SetCoordinates(user, new EntityCoordinates(map.Grid, new Vector2(2.5f, 0.5f)));
        });

        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            Assert.That(cult.SummoningRune, Is.Null);
            Assert.That(cult.Succeeded, Is.False);
            var user = pair.Player!.AttachedEntity!.Value;
            transform.SetCoordinates(user, invocationPosition);
            var ringPosition = new EntityCoordinates(map.Grid, new Vector2(0.5f, 0.9f));
            foreach (var member in selection.AssignedSessions)
            {
                if (member.AttachedEntity is { } body && body != user)
                    transform.SetCoordinates(body, ringPosition);
            }

            Invoke(user, ritual);
            Assert.That(cult.SummoningRune, Is.EqualTo(ritual));
        });

        await pair.RunTicksSync(tickRate * 41);
        await server.WaitAssertion(() =>
        {
            Assert.That(cult.Succeeded, Is.True);
            Assert.That(cult.SummoningRune, Is.Null);
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.PostRound));
            Assert.That(entities.EntityQuery<BloodCultNarSieComponent>().Count(), Is.EqualTo(1));
            var controlled = pair.Player!.AttachedEntity!.Value;
            Assert.That(entities.GetComponent<MetaDataComponent>(controlled).EntityPrototype?.ID,
                Is.EqualTo("ReaperConstruct"));
        });

        await pair.CleanReturnAsync();

        void Invoke(EntityUid user, EntityUid rune)
        {
            var activate = new ActivateInWorldEvent(user, rune, complex: true);
            entities.EventBus.RaiseLocalEvent(rune, activate);
            Assert.That(activate.Handled, Is.True);
        }
    }
}
