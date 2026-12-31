using Content.IntegrationTests.Tests.Interaction;
using Content.Server.Antag.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Mind;
using Content.Shared.NukeOps;
using Content.Shared.Roles;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

/// <summary>
/// Goes through every craft that is not shown in the crafting menu.
/// </summary>
[TestFixture]
public sealed class HiddenCraftsTest : InteractionTest
{
    private const string Rods = "MetalRod";

    [Test]
    public async Task Flamethrower()
    {
        await SpawnTarget("Welder");
        await InteractUsing(Screw);
        await InteractUsing(Rods, 5);
        AssertPrototype("WeaponFlamethrowerUnfinished");
        await InteractUsing("Igniter");
        await InteractUsing(Screw);
        AssertPrototype("WeaponFlamethrower");
    }

    [Test]
    [TestCase("WelderIndustrial")]
    [TestCase("WelderIndustrialAdvanced")]
    [TestCase("WelderExperimental")]
    [TestCase("WelderMini")]
    [TestCase("ImprovedWelder")]
    [TestCase("Cowelder")]
    public async Task OtherWeldersAreNotFlamethrowers(string welder)
    {
        await SpawnTarget(welder);
        await InteractUsing(Screw);
        await InteractUsing(Rods, 5);
        AssertPrototype(welder);
    }

    [Test]
    public async Task Crossbow()
    {
        await SpawnTarget("RifleStock");
        await InteractUsing(Rods, 3);
        AssertPrototype("WeaponPoweredCrossbowUnfinished");
        await InteractUsing(Weld);
        await InteractUsing(Cable, 5);
        await InteractUsing(Plastic, 3);
        await InteractUsing(Cable, 5);
        await InteractUsing(Screw);
        AssertPrototype("WeaponPoweredCrossbow");
    }

    [Test]
    public async Task Stunprod()
    {
        await SpawnTarget("Cablecuffs");
        await InteractUsing(Rods);
        AssertPrototype("ProdUnfinished");
        await InteractUsing("Igniter");
        await InteractUsing("CapacitorStockPart");
        AssertPrototype("Stunprod");

        // Has no cell yet, so it cannot be turned on.
        await Server.WaitPost(() => Assert.That(ItemToggleSys.TryActivate(STarget!.Value, SPlayer), Is.False));
        await InteractUsing("PowerCellMedium");
        await Server.WaitPost(() => Assert.That(ItemToggleSys.TryActivate(STarget!.Value, SPlayer)));
        await RunTicks(5);
        Assert.That(Comp<ItemToggleComponent>().Activated);

        // Taking it apart gives the cell back.
        await InteractUsing(Cut);
        AssertDeleted();
        await AssertEntityLookup(("PowerCellMedium", 1), ("CapacitorStockPart", 1), ("Igniter", 1), (Rods, 1));
    }

    [Test]
    [TestCase("", false)]
    [TestCase("MindRoleTraitor", true)]
    [TestCase("MindRoleTraitorSleeper", true)]
    [TestCase("MindRoleTraitorReinforcement", true)]
    [TestCase("MindRoleNukeops", true)]
    [TestCase("MindRoleNukeopsCommander", true)]
    [TestCase("MindRoleNukeopsMedic", true)]
    [TestCase("MindRoleHeadRevolutionary", false)]
    [TestCase("MindRoleRevolutionary", false)]
    public async Task SnatcherprodIsForSyndicate(string role, bool allowed)
    {
        if (role != "")
            await GiveRole(role);

        await AssembleSnatcherprod(allowed);
    }

    /// <summary>
    /// Clown operatives have the same roles as the ordinary ones, only the game rule is different.
    /// </summary>
    [Test]
    [TestCase("Nukeops", true)]
    [TestCase("LoneOpsSpawn", true)]
    [TestCase("Honkops", false)]
    public async Task SnatcherprodIsNotForClownOperatives(string rule, bool allowed)
    {
        var mind = await GiveRole("MindRoleNukeops");
        EntityUid ruleUid = default;
        await Server.WaitPost(() =>
        {
            SEntMan.AddComponent<NukeOperativeComponent>(SPlayer);
            ruleUid = SEntMan.Spawn(rule);
            SEntMan.GetComponent<AntagSelectionComponent>(ruleUid).AssignedMinds.Add((mind, "Test"));
        });

        await AssembleSnatcherprod(allowed);
        await Server.WaitPost(() => SEntMan.DeleteEntity(ruleUid));
    }

    /// <summary>
    /// These have no operative role in their minds, only the components of their bodies.
    /// </summary>
    [Test]
    [TestCase("NukeOp", true)]
    [TestCase("SyndieSoldier", false)]
    [TestCase("SyndieSoldierTeamLeader", false)]
    [TestCase("SyndieVisitor", false)]
    public async Task SnatcherprodIsNotForSoldiers(string settings, bool allowed)
    {
        await GiveRole("MindRoleGhostRoleTeamAntagonist");
        await Server.WaitPost(() =>
        {
            var components = ProtoMan.Index<RandomHumanoidSettingsPrototype>(settings).Components!;
            foreach (var name in new[] { "NukeOperative", "SyndicateAssemblyBlocked" })
            {
                if (components.TryGetComponent(name, out var component))
                    SEntMan.AddComponent(SPlayer, Factory.GetComponent(component.GetType()));
            }
        });

        await AssembleSnatcherprod(allowed);
    }

    [Test]
    [TestCase("MobHumanSyndicateAgentNukeops")]
    [TestCase("MobHumanLoneNuclearOperative")]
    public async Task SnatcherprodIsForReinforcement(string mob)
    {
        var components = ProtoMan.Index<EntityPrototype>(mob).Components;
        Assert.Multiple(() =>
        {
            Assert.That(components.ContainsKey("NukeOperative"));
            Assert.That(components.ContainsKey("SyndicateAssemblyBlocked"), Is.False);
        });

        await GiveRole("MindRoleGhostRoleTeamAntagonist");
        await Server.WaitPost(() => SEntMan.AddComponent<NukeOperativeComponent>(SPlayer));
        await AssembleSnatcherprod(true);
    }

    private async Task<EntityUid> GiveRole(string role)
    {
        EntityUid mind = default;
        await Server.WaitPost(() =>
        {
            var minds = SEntMan.System<SharedMindSystem>();
            mind = minds.CreateMind(ServerSession.UserId);
            minds.TransferTo(mind, SPlayer);
            SEntMan.System<SharedRoleSystem>().MindAddRole(mind, role, silent: true);
        });
        await RunTicks(5);
        return mind;
    }

    private async Task AssembleSnatcherprod(bool allowed)
    {
        await SpawnTarget("Cablecuffs");
        await InteractUsing(Rods);
        await InteractUsing("Igniter");
        await InteractUsing("Telecrystal", 5);
        AssertPrototype(allowed ? "Snatcherprod" : "ProdUnfinished");

        // The rest of the stack stays in hands.
        var left = HandSys.GetActiveItem((SPlayer, Hands));
        Assert.That(SEntMan.GetComponent<StackComponent>(left!.Value).Count, Is.EqualTo(allowed ? 4 : 5));

        if (allowed)
            return;

        // An ordinary person still can finish the stunprod.
        await InteractUsing("CapacitorStockPart");
        AssertPrototype("Stunprod");
    }

    [Test]
    public async Task Chainsaw()
    {
        await SpawnTarget("SawAdvanced");
        await InteractUsing(Cable, 3);
        await InteractUsing("Plasteel", 5);
        await InteractUsing(Weld);
        AssertPrototype("Chainsaw");
    }

    [Test]
    [TestCase("KitchenKnife")]
    [TestCase("CombatKnife")]
    public async Task MacheteAndClaymore(string knife)
    {
        await SpawnTarget(knife);
        await InteractUsing(Weld);

        // A cold knife does not fit.
        await InteractUsing(knife);
        AssertPrototype(knife);

        await InsertHeatedKnife(knife);
        AssertPrototype("Machete");

        await InteractUsing(Weld);
        await InsertHeatedKnife(knife);
        AssertPrototype("Claymore");
    }

    /// <summary>
    /// Heats another knife and uses it on the current target.
    /// </summary>
    private async Task InsertHeatedKnife(string knife)
    {
        var sword = Target;
        var heated = await SpawnTarget(knife);
        await InteractUsing(Weld);
        Assert.That(SEntMan.System<TagSystem>().HasTag(ToServer(heated), "WeldedKnife"));
        await Pickup(heated);

        Target = sword;
        await Interact();
    }

    [Test]
    public async Task DoubleToySword()
    {
        await SpawnTarget("ToySword");
        await PlaceInHands("ToySword", enableToggleable: false);
        await Interact();
        AssertPrototype("ToySwordDouble");
    }

    [Test]
    public async Task DoubleEnergySword()
    {
        await SpawnTarget("EnergySword");
        await PlaceInHands("EnergySword", enableToggleable: false);
        await Interact();
        AssertPrototype("EnergySwordDouble");
        Assert.That(HandSys.GetActiveItem((SPlayer, Hands)), Is.Null);
    }

    [Test]
    [TestCase("GasPipeStraight")]
    [TestCase("GasPipeStraightAlt1")]
    [TestCase("GasPipeStraightAlt2")]
    public async Task ImprovisedShell(string pipe)
    {
        await SpawnTarget(pipe);

        // A pipe in use is safe.
        await InteractUsing(Cut);
        AssertPrototype(pipe);

        await Server.WaitPost(() => Transform.Unanchor(STarget!.Value));
        await RunTicks(5);
        await InteractUsing(Cut);
        AssertDeleted();
        await AssertEntityLookup(("PipeCut", 4));

        Target = SEntMan.GetNetEntity(await FindEntity("PipeCut"));
        await InteractUsing(Steel);
        AssertPrototype("PipeCutClosed");

        // Has no fuel yet.
        await InteractUsing(Cable);
        await InteractUsing(Screw);
        AssertPrototype("PipeCutClosed");

        await Server.WaitPost(() =>
        {
            var solutions = SEntMan.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetRefillableSolution(STarget!.Value, out var solution, out _));
            Assert.That(solutions.TryAddReagent(solution!.Value, "WeldingFuel", 5));
        });

        await InteractUsing(Cable);
        await InteractUsing(Screw);
        AssertPrototype("ShellShotgunImprovised");
    }

    [Test]
    public async Task MenuCrafts()
    {
        await PlaceInHands(Steel);
        await CraftItem("KeyMetal");
        await FindEntity("KeyMetal");

        await PlaceInHands(Plastic);
        await CraftItem("KeyForm");
        await FindEntity("KeyForm");

        await SpawnEntity((Rods, 1), SEntMan.GetCoordinates(PlayerCoords));
        await SpawnEntity(("CableApcStack", 1), SEntMan.GetCoordinates(PlayerCoords));
        await SpawnEntity(("Igniter", 1), SEntMan.GetCoordinates(PlayerCoords));
        await SpawnEntity(("CapacitorStockPart", 1), SEntMan.GetCoordinates(PlayerCoords));
        await SpawnEntity((Cable, 15), SEntMan.GetCoordinates(PlayerCoords));
        await CraftItem("makeshiftstunprod");
        await FindEntity("Stunprod");

        for (var i = 0; i < 5; i++)
        {
            await SpawnEntity(("FoodPoppy", 1), SEntMan.GetCoordinates(PlayerCoords));
        }

        await SpawnEntity(("MaterialCotton1", 1), SEntMan.GetCoordinates(PlayerCoords));
        await CraftItem("PoppyBouquet");
        await FindEntity("PoppyBouquet");
    }

    [Test]
    [TestCase("ClothingUnderwearSocksWeb")]
    [TestCase("ClothingUnderwearBottomWebLower")]
    public async Task WebUnderwearIsForSpiders(string item)
    {
        await PlaceInHands("WebSilk", 2);
        await CraftItem(item, shouldSucceed: false);

        await Server.WaitPost(() => SEntMan.System<TagSystem>().AddTag(SPlayer, "SpiderCraft"));
        await CraftItem(item);
        await FindEntity(item);
    }
}
