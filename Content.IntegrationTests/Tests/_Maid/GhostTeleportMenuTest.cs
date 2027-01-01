using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server.Antag.Components;
using Content.Server.GameTicking;
using Content.Server.Ghost;
using Content.Server.Objectives.Components;
using Content.Server.Polymorph.Systems;
using Content.Server.Zombies;
using Content.Shared._White.Antag;
using Content.Shared.Ghost;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.NukeOps;
using Content.Shared.Roles;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Warps;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class GhostTeleportMenuTest
{
    /// <summary>
    /// Entity, its mind role and the job shown in the common list.
    /// </summary>
    private static readonly (string Mob, string Role, string Job)[] OrdinaryPlayers =
    [
        ("MobMouse", "MindRoleGhostRoleSentientAnimal", "role-type-sentient-animal-name"),
        ("MobMonkey", "MindRoleGhostRoleSentientAnimal", "role-type-sentient-animal-name"),
        ("MobMothroach", "MindRoleGhostRoleSentientAnimal", "role-type-sentient-animal-name"),
        ("MobMouseCancer", "MindRoleGhostRoleSentientAnimal", "role-type-sentient-animal-name"),
        ("MobCorgiIan", "MindRoleGhostRoleFamiliar", "role-type-sentient-animal-name"),
        ("MobMothSyndy", "MindRoleGhostRoleTeamAntagonist", "role-type-sentient-animal-name"),
        ("MobBingle", "MindRoleGhostRoleTeamAntagonist", "role-type-sentient-animal-name"),
        ("MobLesserSlaughterDemon", "MindRoleGhostRoleSoloAntagonist", "role-type-sentient-animal-name"),
        ("MobHellspawn", "MindRoleGhostRoleSoloAntagonist", "role-type-sentient-animal-name"),
        ("MobCow", "MindRoleGhostRoleNeutral", "role-type-sentient-animal-name"),
        ("MobMonkeySyndicateAgent", "MindRoleGhostRoleFamiliar", "role-type-sentient-animal-name"),
        ("MobMonkeySyndicateAgentNukeops", "MindRoleGhostRoleFamiliar", "role-type-sentient-animal-name"),
        ("MobKoboldSyndicateAgent", "MindRoleGhostRoleFamiliar", "role-type-sentient-animal-name"),
        ("MobHumanSyndicateAgent", "MindRoleGhostRoleFamiliar", "ghost-teleport-menu-unknown-job"),
        ("PlayerBorgSyndicateAssaultGhostRole", "MindRoleGhostRoleNeutral", "ghost-teleport-menu-unknown-job"),
        ("PlayerBorgSyndicateSaboteurGhostRole", "MindRoleGhostRoleNeutral", "ghost-teleport-menu-unknown-job"),
        ("PlayerBorgSyndicateMedicalBattery", "MindRoleGhostRoleNeutral", "ghost-teleport-menu-unknown-job"),
        ("PlayerBorgDerelictSyndicateAssaultGhostRole", "MindRoleGhostRoleSilicon", "ghost-teleport-menu-unknown-job"),
        ("XenoborgEngi", "MindRoleGhostRoleSilicon", "ghost-teleport-menu-unknown-job"),
        ("XenoborgHeavy", "MindRoleGhostRoleSilicon", "ghost-teleport-menu-unknown-job"),
        ("MobHuman", "MindRoleTraitor", "ghost-teleport-menu-unknown-job"),
        ("MobHuman", "MindRoleTerminator", "ghost-teleport-menu-unknown-job"),
        ("MobHuman", "MindRoleAbductorVictim", "ghost-teleport-menu-unknown-job"),
        ("MobHuman", "MindRoleInitialInfected", "ghost-teleport-menu-unknown-job"),
        ("MobHuman", "MindRoleBlob", "ghost-teleport-menu-unknown-job"),
    ];

    /// <summary>
    /// Entity, its mind role and the name shown with the silicons.
    /// </summary>
    private static readonly (string Mob, string Role, string Name)[] Silicons =
    [
        ("BorgChassisGeneric", "MindRoleSubvertedSilicon", "job-name-borg"),
        ("BorgChassisGeneric", "MindRoleGhostRoleSilicon", "job-name-borg"),
        ("PlayerBorgDerelictGhostRole", "MindRoleGhostRoleNeutral", "job-name-borg"),
        ("PlayerBorgUristGhostRole", "MindRoleGhostRoleNeutral", "job-name-borg"),
        ("StationAiBrain", "MindRoleGhostRoleSilicon", "job-name-station-ai"),
        ("Drone", "MindRoleGhostRoleSilicon", "role-type-silicon-name"),
        ("MobCleanBot", "MindRoleGhostRoleNeutral", "role-type-silicon-name"),
        ("MobFillBot", "MindRoleGhostRoleNeutral", "role-type-silicon-name"),
        ("MobFireBot", "MindRoleGhostRoleNeutral", "role-type-silicon-name"),
        ("MobGoidaBot", "MindRoleGhostRoleNeutral", "role-type-silicon-name"),
        ("MobHonkBot", "MindRoleGhostRoleFreeAgentHarmless", "role-type-silicon-name"),
        ("MobJonkBot", "MindRoleGhostRoleFreeAgentHarmless", "role-type-silicon-name"),
        ("MobMedibot", "MindRoleGhostRoleNeutral", "role-type-silicon-name"),
        ("MobMimeBot", "MindRoleGhostRoleFreeAgentHarmless", "role-type-silicon-name"),
        ("MobMineBot", "MindRoleGhostRoleNeutral", "role-type-silicon-name"),
        ("MobPlantbot", "MindRoleGhostRoleNeutral", "role-type-silicon-name"),
        ("MobSupplyBot", "MindRoleGhostRoleNeutral", "role-type-silicon-name"),
        ("MobWeldbot", "MindRoleGhostRoleNeutral", "role-type-silicon-name"),
    ];

    /// <summary>
    /// Entity, its mind role and the group shown in the antagonist section.
    /// </summary>
    private static readonly (string Mob, string Role, string Group)[] OpenAntagonists =
    [
        ("MobHuman", "MindRoleWizard", "global-antagonist-wizard-name"),
        ("MobHuman", "MindRoleNukeops", "global-antagonist-nukeops-name"),
        ("MobHuman", "MindRoleNukeopsCommander", "global-antagonist-nukeops-name"),
        ("MobHumanSyndicateAgentNukeops", "MindRoleGhostRoleTeamAntagonist", "global-antagonist-nukeops-name"),
        ("MobHuman", "MindRoleNinja", "global-antagonist-ninja-name"),
        ("MobHuman", "MindRoleLoneAbductor", "global-antagonist-abductor-name"),
        ("MobHuman", "MindRoleAbductorAgent", "global-antagonist-abductor-name"),
        ("MobHuman", "MindRoleAbductorScientist", "global-antagonist-abductor-name"),
        ("MobHuman", "MindRolePirate", "global-antagonist-pirate-name"),
        ("MobDragon", "MindRoleDragon", "global-antagonist-dragon-name"),
        ("MobRatKing", "MindRoleGhostRoleSoloAntagonist", "global-antagonist-rats-name"),
        ("MobXenomorphDrone", "MindRoleXenomorph", "roles-antag-xenomorph-name"),
        ("MobGiantSpiderAngry", null, "global-antagonist-spider-name"),
        ("MobClownSpider", null, "global-antagonist-spider-clown-name"),
        ("MobRatServant", null, "global-antagonist-rats-name"),
        ("MobMousePlague", null, "global-antagonist-plague-rat-name"),
        ("MobPlagueRatLarge", null, "global-antagonist-plague-rat-name"),
        ("MobAdultSlimesBlueAngry", null, "global-antagonist-slime-name"),
        ("MobRevenant", null, "global-antagonist-revenant-name"),
        ("MobCatSyndy", "MindRoleGhostRoleTeamAntagonist", "ghost-role-information-SyndiCat-name"),
        ("MobDragonDungeon", "MindRoleGhostRoleTeamAntagonist", "global-antagonist-dragon-name"),
        ("MobCarpDungeon", null, "global-antagonist-carp-name"),
        ("MobSharkDragon", "MindRoleGhostRoleTeamAntagonist", "global-antagonist-carp-name"),
        ("CMMobXenoQueen", "MindRoleGhostRoleNeutral", "roles-antag-xenomorph-name"),
        ("CMMobXenoQueenSentient", "MindRoleGhostRoleNeutral", "roles-antag-xenomorph-name"),
        ("CMMobXenoKing", null, "roles-antag-xenomorph-name"),
        ("CMMobXenoRogueKingSentient", "MindRoleGhostRoleSoloAntagonist", "roles-antag-xenomorph-name"),
        ("MobXenomorphQueen", "MindRoleGhostRoleTeamAntagonist", "roles-antag-xenomorph-name"),
        ("MobXenomorphQueenDungeon", "MindRoleGhostRoleNeutral", "roles-antag-xenomorph-name"),
        ("ReagentSlime", "MindRoleGhostRoleNeutral", "global-antagonist-slime-name"),
        ("MobFleshJared", "MindRoleGhostRoleNeutral", "global-antagonist-flesh-name"),
        ("MobAbomination", null, "global-antagonist-flesh-name"),
        ("MobLuminousPerson", "MindRoleGhostRoleNeutral", "global-antagonist-luminous-name"),
    ];

    [Test]
    public async Task PlayersAndAntagonistsAreSorted()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entMan = server.EntMan;
        var ghosts = entMan.System<GhostSystem>();
        var roles = entMan.System<SharedRoleSystem>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var loc = server.ResolveDependency<ILocalizationManager>();

        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var (mob, role, job) in OrdinaryPlayers)
                {
                    var uid = SpawnPlayer(entMan, mob, role, map.GridCoords);
                    ghosts.GetPlayerAndAntagonistWarps(EntityUid.Invalid, out var players, out var antagonists);

                    var warp = Find(entMan, players, uid);
                    Assert.That(warp?.JobName, Is.EqualTo(loc.GetString(job)), $"{mob} with {role}");
                    Assert.That(warp?.DepartmentId, Is.EqualTo("Specific"), $"{mob} with {role}");
                    Assert.That(warp?.IsAlive, Is.True, $"{mob} with {role}");
                    Assert.That(Find(entMan, antagonists, uid), Is.Null, $"{mob} with {role} is revealed");
                    DeleteSilicon(entMan, uid);
                }

                foreach (var (mob, role, name) in Silicons)
                {
                    var empty = entMan.SpawnEntity(mob, map.GridCoords);
                    var uid = SpawnPlayer(entMan, mob, role, map.GridCoords);
                    ghosts.GetPlayerAndAntagonistWarps(EntityUid.Invalid, out var players, out var antagonists);

                    Assert.That(Find(entMan, players, uid)?.DepartmentId, Is.EqualTo("Silicon"), $"{mob} with {role}");
                    Assert.That(Find(entMan, players, uid)?.JobName, Is.EqualTo(loc.GetString(name)), $"{mob} with {role}");
                    Assert.That(Find(entMan, antagonists, uid), Is.Null, $"{mob} with {role} is revealed");
                    Assert.That(Find(entMan, players, empty), Is.Null, $"{mob} without a player is listed");
                    DeleteSilicon(entMan, uid);
                    entMan.DeleteEntity(empty);
                }

                foreach (var (mob, role, group) in OpenAntagonists)
                {
                    var uid = SpawnPlayer(entMan, mob, role, map.GridCoords);
                    ghosts.GetPlayerAndAntagonistWarps(EntityUid.Invalid, out var players, out var antagonists);

                    Assert.That(Find(entMan, antagonists, uid)?.GroupName, Is.EqualTo(loc.GetString(group)), $"{mob} with {role}");
                    Assert.That(Find(entMan, players, uid), Is.Null, $"{mob} with {role} is listed twice");
                    entMan.DeleteEntity(uid);
                }

                // Hostile creatures without a group of their own go by their name, whatever role the player has.
                foreach (var (mob, role) in new[]
                         {
                             ("MobBehonkerElectrical", "MindRoleGhostRoleSoloAntagonist"),
                             ("MobBearSpace", "MindRoleGhostRoleNeutral"),
                             ("MobLavalandGoliath", null),
                             ("LavalandBossAshDrake", "MindRoleGhostRoleNeutral"),
                             ("MobHierophant", "MindRoleGhostRoleNeutral"),
                             ("LavalandElitePandora", null),
                         })
                {
                    var uid = SpawnPlayer(entMan, mob, role, map.GridCoords);
                    ghosts.GetPlayerAndAntagonistWarps(EntityUid.Invalid, out var players, out var antagonists);
                    Assert.That(Find(entMan, antagonists, uid)?.GroupName, Is.EqualTo(protoMan.Index(mob).Name).IgnoreCase, mob);
                    Assert.That(Find(entMan, players, uid), Is.Null, $"{mob} is listed twice");
                    entMan.DeleteEntity(uid);
                }

                foreach (var guardian in new[] { "MobHoloparasiteGuardian", "MobIfritGuardian", "MobHoloClownGuardian" })
                {
                    var uid = SpawnPlayer(entMan, guardian, "MindRoleGhostRoleFamiliar", map.GridCoords);
                    ghosts.GetPlayerAndAntagonistWarps(EntityUid.Invalid, out var players, out var antagonists);
                    Assert.That(Find(entMan, players, uid), Is.Null, $"{guardian} is listed");
                    Assert.That(Find(entMan, antagonists, uid), Is.Null, $"{guardian} is listed");
                    entMan.DeleteEntity(uid);
                }

                var mouse = SpawnPlayer(entMan, "MobMouse", "MindRoleGhostRoleSentientAnimal", map.GridCoords);
                entMan.System<SharedMindSystem>().TryGetMind(mouse, out var mouseMind, out _);
                Assert.That(roles.MindIsAntagonist(mouseMind), Is.False);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task StateDecidesTheSection()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entMan = server.EntMan;
        var ghosts = entMan.System<GhostSystem>();
        var mobState = entMan.System<MobStateSystem>();
        var loc = server.ResolveDependency<ILocalizationManager>();

        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var critical = SpawnPlayer(entMan, "MobHuman", null, map.GridCoords);
            var dead = SpawnPlayer(entMan, "MobHuman", "MindRoleWizard", map.GridCoords);
            var zombie = SpawnPlayer(entMan, "MobHuman", null, map.GridCoords);
            var emptyMonkey = entMan.SpawnEntity("MobMonkey", map.GridCoords);
            var emptyMouse = entMan.SpawnEntity("MobMouse", map.GridCoords);
            mobState.ChangeMobState(critical, MobState.Critical);
            mobState.ChangeMobState(dead, MobState.Dead);
            entMan.System<ZombieSystem>().ZombifyEntity(zombie);

            ghosts.GetPlayerAndAntagonistWarps(EntityUid.Invalid, out var players, out var antagonists);

            Assert.Multiple(() =>
            {
                Assert.That(Find(entMan, players, critical)?.IsAlive, Is.True, "Critical player is missing");
                Assert.That(Find(entMan, players, critical)?.IsDead, Is.False);
                Assert.That(Find(entMan, players, dead)?.IsDead, Is.True);
                Assert.That(Find(entMan, players, dead)?.IsAlive, Is.False);
                Assert.That(Find(entMan, antagonists, zombie)?.GroupName, Is.EqualTo(loc.GetString("global-antagonist-zombie-name")));
                Assert.That(Find(entMan, players, emptyMonkey), Is.Null, "Monkey without a player is listed");
                Assert.That(Find(entMan, players, emptyMouse), Is.Null, "Mouse without a player is listed");
            });
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Nobody plays as these. The first ones are listed near the station only, the others are not listed at all.
    /// </summary>
    [Test]
    public async Task BotsAreHidden()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true, DummyTicker = false });
        var server = pair.Server;
        var entMan = server.EntMan;
        var ghosts = entMan.System<GhostSystem>();

        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var stationMap = entMan.System<GameTicker>().DefaultMap;
            Assert.That(stationMap, Is.Not.EqualTo(MapId.Nullspace));
            Assert.That(stationMap, Is.Not.EqualTo(map.MapId));
            var station = new EntityCoordinates(entMan.System<SharedMapSystem>().GetMap(stationMap), Vector2.Zero);

            Assert.Multiple(() =>
            {
                foreach (var mob in new[] { "MobGiantSpiderAngry", "MobClownSpider", "MobAdultSlimesBlueAngry", "MobRatServant" })
                {
                    var near = entMan.SpawnEntity(mob, station);
                    var far = entMan.SpawnEntity(mob, map.GridCoords);
                    var played = SpawnPlayer(entMan, mob, null, map.GridCoords);
                    ghosts.GetPlayerAndAntagonistWarps(EntityUid.Invalid, out _, out var antagonists);

                    Assert.That(Find(entMan, antagonists, near), Is.Not.Null, $"{mob} near the station is missing");
                    Assert.That(Find(entMan, antagonists, far), Is.Null, $"{mob} away from the station is listed");
                    Assert.That(Find(entMan, antagonists, played), Is.Not.Null, $"Player as {mob} is missing");
                }

                foreach (var mob in new[]
                         {
                             "ReagentSlime", "MobFleshJared", "MobLuminousPerson", "MobHuman", "SalvageHumanCorpse",
                             "MobRandomServiceCorpse", "MobCarp", "MobWatcherLavaland", "MobMonkey", "MobKobold",
                             "MobSyndicateFootsoldier", "MobSyndicateFootsoldierPilot",
                         })
                {
                    foreach (var coords in new[] { station, map.GridCoords })
                    {
                        var uid = entMan.SpawnEntity(mob, coords);
                        ghosts.GetPlayerAndAntagonistWarps(EntityUid.Invalid, out var players, out var antagonists);
                        Assert.That(Find(entMan, players, uid), Is.Null, $"{mob} is listed");
                        Assert.That(Find(entMan, antagonists, uid), Is.Null, $"{mob} is listed");
                    }
                }
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task JobIsKept()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var entMan = server.EntMan;
        var ghosts = entMan.System<GhostSystem>();
        var minds = entMan.System<SharedMindSystem>();
        var loc = server.ResolveDependency<ILocalizationManager>();

        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var doctor = SpawnPlayer(entMan, "MobHuman", null, map.GridCoords, "MedicalDoctor");
            minds.TryGetMind(doctor, out var doctorMind, out _);

            var clone = SpawnPlayer(entMan, "MobHuman", "MindRoleParadoxClone", map.GridCoords);
            entMan.AddComponent<TargetOverrideComponent>(clone).Target = doctorMind;

            // The player goes from one body to another and then leaves for good.
            var corpse = entMan.SpawnEntity("MobHuman", map.GridCoords);
            var left = entMan.SpawnEntity("MobHuman", map.GridCoords);
            var mind = minds.CreateMind(server.PlayerMan.Sessions.Single().UserId);
            minds.TransferTo(mind, corpse);
            entMan.System<SharedRoleSystem>().MindAddJobRole(mind, silent: true, jobPrototype: "MedicalDoctor");
            minds.TransferTo(mind, left);
            minds.TransferTo(mind, entMan.SpawnEntity("MobObserver", map.GridCoords));
            entMan.System<MobStateSystem>().ChangeMobState(corpse, MobState.Dead);

            var stored = SpawnPlayer(entMan, "MobHuman", null, map.GridCoords, "MedicalDoctor");
            entMan.System<MetaDataSystem>().SetEntityPaused(stored, true);

            // Shapeshifting must not turn a player into a carp for the menu.
            var human = SpawnPlayer(entMan, "MobHuman", null, map.GridCoords, "MedicalDoctor");
            var carp = entMan.System<PolymorphSystem>().PolymorphEntity(human, "ShapeshiftCarp")!.Value;

            ghosts.GetPlayerAndAntagonistWarps(EntityUid.Invalid, out var players, out var antagonists);

            Assert.Multiple(() =>
            {
                foreach (var body in new[] { doctor, clone, left, corpse, carp })
                {
                    Assert.That(Find(entMan, players, body)?.JobName, Is.EqualTo(loc.GetString("job-name-doctor")));
                    Assert.That(Find(entMan, players, body)?.DepartmentId, Is.EqualTo("Medical"));
                }

                Assert.That(Find(entMan, players, stored), Is.Null, "Body in cryosleep is listed");
                Assert.That(Find(entMan, players, human), Is.Null, "Body stored by a polymorph is listed");
                Assert.That(Find(entMan, antagonists, carp), Is.Null, "Player turned into a carp is an antagonist");
                Assert.That(Find(entMan, players, clone)?.IsAlive, Is.True);
                Assert.That(Find(entMan, players, clone)?.IsLeft, Is.False);
                Assert.That(Find(entMan, players, left)?.IsLeft, Is.True);
                Assert.That(Find(entMan, players, corpse)?.IsLeft, Is.False);
                Assert.That(Find(entMan, players, corpse)?.IsDead, Is.True);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PrototypesAreMarked()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var factory = server.ResolveDependency<IComponentFactory>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();

        await server.WaitAssertion(() =>
        {
            foreach (var rule in new[] { "LoneOpsSpawn", "TokenLoneOpsSpawn" })
            {
                Assert.That(protoMan.Index(rule).TryGetComponent<AntagSelectionComponent>(out var selection, factory));
                Assert.That(selection!.Definitions, Has.Count.EqualTo(1));

                var components = selection.Definitions[0].Components;
                Assert.That(components.ContainsKey(factory.GetComponentName<NukeOperativeComponent>()));
                Assert.That(components.TryGetComponent(factory.GetComponentName<GlobalAntagonistComponent>(), out var antagonist));
                Assert.That(((GlobalAntagonistComponent) antagonist!).AntagonistPrototype?.Id, Is.EqualTo("globalAntagonistLoneops"));
            }

            Assert.That(protoMan.Index("NukeDisk").TryGetComponent<WarpPointComponent>(out var disk, factory));
            Assert.That(disk!.Location, Is.EqualTo("Диск ядерной аутентификации"));
            Assert.That(disk.Follow, Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    [TestCase("Captain", "Command")]
    [TestCase("HeadOfPersonnel", "Command")]
    [TestCase("Quartermaster", "Command")]
    [TestCase("HeadOfSecurity", "Command")]
    [TestCase("ChiefMedicalOfficer", "Command")]
    [TestCase("ERTLeader", "CentralCommand")]
    [TestCase("SeniorEngineer", "Engineering")]
    [TestCase("SeniorPhysician", "Medical")]
    [TestCase("SeniorResearcher", "Science")]
    [TestCase("SeniorOfficer", "Security")]
    [TestCase("SeniorSalvageSpecialist", "Cargo")]
    [TestCase("SecurityOfficer", "Security")]
    [TestCase("MedicalDoctor", "Medical")]
    [TestCase("Psychologist", "Medical")]
    [TestCase("Scientist", "Science")]
    [TestCase("StationEngineer", "Engineering")]
    [TestCase("CargoTechnician", "Cargo")]
    [TestCase("Bartender", "Civilian")]
    [TestCase("Lawyer", "Lawyer")]
    public async Task DepartmentIsRight(string job, string department)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var player = SpawnPlayer(entMan, "MobHuman", null, map.GridCoords, job);
            entMan.System<GhostSystem>().GetPlayerAndAntagonistWarps(EntityUid.Invalid, out var players, out _);

            Assert.That(Find(entMan, players, player)?.DepartmentId, Is.EqualTo(department));
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Silicons picked in the lobby are remembered like the rest of the crew, those taken as a ghost role are not.
    /// </summary>
    [Test]
    public async Task CrewSiliconIsRemembered()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var entMan = server.EntMan;
        var ghosts = entMan.System<GhostSystem>();
        var minds = entMan.System<SharedMindSystem>();
        var roles = entMan.System<SharedRoleSystem>();
        var loc = server.ResolveDependency<ILocalizationManager>();

        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            EntityUid SpawnLeft(string mob, string role, string job)
            {
                var uid = SpawnPlayer(entMan, mob, role, map.GridCoords, job);
                minds.TryGetMind(uid, out var mindId, out _);
                minds.TransferTo(mindId, entMan.SpawnEntity("MobObserver", map.GridCoords));
                return uid;
            }

            void Store(EntityUid brain, string holder)
            {
                var containers = entMan.System<SharedContainerSystem>();
                var slot = containers.GetContainer(entMan.SpawnEntity(holder, map.GridCoords), StationAiHolderComponent.Container);
                Assert.That(containers.Insert(brain, slot), $"The AI does not fit into {holder}");
            }

            var played = entMan.SpawnEntity("PlayerBorgBattery", map.GridCoords);
            var mind = minds.CreateMind(server.PlayerMan.Sessions.Single().UserId);
            minds.TransferTo(mind, played);
            roles.MindAddJobRole(mind, silent: true, jobPrototype: "Borg");

            var left = SpawnLeft("PlayerBorgBattery", null, "Borg");
            var ai = SpawnLeft("StationAiBrain", null, "StationAi");
            Store(ai, "PlayerStationAiEmpty");
            var aiInCard = SpawnLeft("StationAiBrain", null, "StationAi");
            Store(aiInCard, "Intellicard");
            var playedAi = SpawnPlayer(entMan, "StationAiBrain", null, map.GridCoords, "StationAi");
            Store(playedAi, "PlayerStationAiEmpty");
            var dead = SpawnPlayer(entMan, "PlayerBorgBattery", null, map.GridCoords, "Borg");
            entMan.System<MobStateSystem>().ChangeMobState(dead, MobState.Dead);

            var ghostRole = SpawnPlayer(entMan, "BorgChassisGeneric", "MindRoleGhostRoleSilicon", map.GridCoords, "Borg");
            var ghostRoleLeft = SpawnLeft("BorgChassisGeneric", "MindRoleGhostRoleSilicon", "Borg");
            // The brain of an officer put into a borg.
            var converted = SpawnPlayer(entMan, "BorgChassisGeneric", null, map.GridCoords, "SecurityOfficer");
            var convertedLeft = SpawnLeft("BorgChassisGeneric", null, "SecurityOfficer");
            var petLeft = SpawnLeft("MobCorgiIan", "MindRoleGhostRoleFamiliar", null);
            var empty = entMan.SpawnEntity("PlayerBorgBattery", map.GridCoords);

            ghosts.GetPlayerAndAntagonistWarps(EntityUid.Invalid, out var players, out var antagonists);

            Assert.Multiple(() =>
            {
                foreach (var (uid, job) in new[]
                         {
                             (played, "job-name-borg"), (left, "job-name-borg"), (dead, "job-name-borg"),
                             (ghostRole, "job-name-borg"), (converted, "job-name-borg"), (ai, "job-name-station-ai"),
                             (aiInCard, "job-name-station-ai"), (playedAi, "job-name-station-ai"),
                         })
                {
                    Assert.That(Find(entMan, players, uid)?.JobName, Is.EqualTo(loc.GetString(job)), entMan.ToPrettyString(uid).ToString());
                    Assert.That(Find(entMan, players, uid)?.DepartmentId, Is.EqualTo("Silicon"), entMan.ToPrettyString(uid).ToString());
                }

                Assert.That(Find(entMan, players, played)?.IsLeft, Is.False);
                Assert.That(Find(entMan, players, played)?.IsAlive, Is.True);
                Assert.That(Find(entMan, players, left)?.IsLeft, Is.True);
                Assert.That(Find(entMan, players, ai)?.IsLeft, Is.True);
                Assert.That(Find(entMan, players, aiInCard)?.IsLeft, Is.True);
                Assert.That(Find(entMan, players, dead)?.IsDead, Is.True);
                Assert.That(Find(entMan, players, dead)?.IsLeft, Is.False);

                foreach (var uid in new[] { ghostRoleLeft, convertedLeft, petLeft, empty })
                {
                    Assert.That(Find(entMan, players, uid), Is.Null, $"{entMan.ToPrettyString(uid)} is listed");
                    Assert.That(Find(entMan, antagonists, uid), Is.Null, $"{entMan.ToPrettyString(uid)} is listed");
                }
            });
        });

        await pair.CleanReturnAsync();
    }

    private static EntityUid SpawnPlayer(IEntityManager entMan, string mob, string role, EntityCoordinates coords, string job = null)
    {
        var minds = entMan.System<SharedMindSystem>();
        var uid = entMan.SpawnEntity(mob, coords);
        var mind = minds.CreateMind(null);
        minds.TransferTo(mind, uid);

        if (role != null)
            entMan.System<SharedRoleSystem>().MindAddRole(mind, role, silent: true);

        if (job != null)
            entMan.System<SharedRoleSystem>().MindAddJobRole(mind, silent: true, jobPrototype: job);

        return uid;
    }

    /// <summary>
    /// Deleting a subverted silicon together with its laws and its player logs an error.
    /// </summary>
    private static void DeleteSilicon(IEntityManager entMan, EntityUid uid)
    {
        entMan.RemoveComponent<SiliconLawProviderComponent>(uid);
        entMan.DeleteEntity(uid);
    }

    private static GhostWarpPlayer? Find(IEntityManager entMan, List<GhostWarpPlayer> warps, EntityUid uid)
    {
        var target = entMan.GetNetEntity(uid);
        return warps.Where(w => w.Entity == target).Select(w => (GhostWarpPlayer?) w).SingleOrDefault();
    }

    private static GhostWarpGlobalAntagonist? Find(IEntityManager entMan, List<GhostWarpGlobalAntagonist> warps, EntityUid uid)
    {
        var target = entMan.GetNetEntity(uid);
        return warps.Where(w => w.Entity == target).Select(w => (GhostWarpGlobalAntagonist?) w).SingleOrDefault();
    }
}
