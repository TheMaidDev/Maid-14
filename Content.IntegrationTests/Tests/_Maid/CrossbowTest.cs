#nullable enable
using System.Linq;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server._Maid.Weapons.Crossbow;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared._Maid.Weapons.Crossbow;
using Content.Shared.ActionBlocker;
using Content.Shared.Damage;
using Content.Shared.Projectiles;
using Content.Shared.Stacks;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class CrossbowTest : InteractionTest
{
    private const string Ammo = "ballistic-ammo";

    private Entity<CrossbowComponent> _crossbow;

    /// <summary>
    /// A straight corridor to the right of the player with gravity.
    /// </summary>
    private async Task Prepare()
    {
        for (var x = -2; x <= 20; x++)
        {
            await SetTile(Plating, SEntMan.GetNetCoordinates(new EntityCoordinates(MapData.Grid, x + 0.5f, 0.5f)), MapData.Grid);
        }

        await AddGravity();

        var crossbow = ToServer(await SpawnTarget("WeaponPoweredCrossbow"));
        _crossbow = (crossbow, SEntMan.GetComponent<CrossbowComponent>(crossbow));
    }

    private EntityCoordinates At(float x)
    {
        return new EntityCoordinates(MapData.Grid, x + 0.5f, 0.5f);
    }

    private int Loaded()
    {
        return SEntMan.System<SharedContainerSystem>().GetContainer(_crossbow, Ammo).ContainedEntities.Count;
    }

    private async Task<EntityUid> Shoot(EntityCoordinates target)
    {
        var bolt = SEntMan.System<SharedContainerSystem>().GetContainer(_crossbow, Ammo).ContainedEntities[0];
        await Pickup(SEntMan.GetNetEntity(_crossbow));

        // Does nothing until drawn.
        await Attack(target);
        Assert.That(Loaded(), Is.EqualTo(1));

        await UseInHand();
        await RunTicks(5);
        Assert.Multiple(() =>
        {
            Assert.That(_crossbow.Comp.Drawn);
            Assert.That(Loaded(), Is.EqualTo(1));
        });

        await RunSeconds(2.5f);
        await Attack(target);
        Assert.Multiple(() =>
        {
            Assert.That(_crossbow.Comp.Drawn, Is.False);
            Assert.That(Loaded(), Is.Zero);
        });
        return bolt;
    }

    private async Task Attack(EntityCoordinates target)
    {
        await Server.WaitPost(() =>
        {
            var gun = SEntMan.GetComponent<GunComponent>(_crossbow);
            SEntMan.System<GunSystem>().AttemptShoot(SPlayer, _crossbow, gun, target);
        });
        await RunTicks(1);
    }

    [Test]
    [TestCase("PartRodMetal1", 1)]
    [TestCase("PartRodMetal10", 10)]
    [TestCase("PartRodMetal", 30)]
    public async Task LoadsSingleRod(string rod, int count)
    {
        await Prepare();

        await Server.WaitPost(() => SEntMan.SpawnAtPosition(rod, SEntMan.GetCoordinates(PlayerCoords)));
        await RunTicks(1);
        var stack = await FindEntity(rod);
        await Pickup(SEntMan.GetNetEntity(stack));
        await Interact();

        Assert.That(Loaded(), Is.EqualTo(1));
        var bolt = SEntMan.System<SharedContainerSystem>().GetContainer(_crossbow, Ammo).ContainedEntities[0];
        Assert.That(SEntMan.GetComponent<StackComponent>(bolt).Count, Is.EqualTo(1));

        var left = HandSys.GetActiveItem((SPlayer, Hands));
        if (count == 1)
            Assert.That(left, Is.Null);
        else
            Assert.That(SEntMan.GetComponent<StackComponent>(left!.Value).Count, Is.EqualTo(count - 1));

        // Only one rod fits.
        if (count > 1)
        {
            await Interact();
            Assert.That(Loaded(), Is.EqualTo(1));
            Assert.That(SEntMan.GetComponent<StackComponent>(left!.Value).Count, Is.EqualTo(count - 1));
        }
    }

    [Test]
    public async Task UnpoweredShotHurtsAndSticks()
    {
        await Prepare();
        var victim = await SpawnEntity("MobHuman", At(4));
        await InteractUsing(Rod);
        var bolt = await Shoot(At(4));
        await RunSeconds(1);

        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.GetComponent<DamageableComponent>(victim).Damage["Piercing"].Float(), Is.EqualTo(7.5f).Within(0.1f));
            Assert.That(SEntMan.HasComponent<ImpaledComponent>(victim), Is.False);
            Assert.That(SEntMan.GetComponent<EmbeddableProjectileComponent>(bolt).EmbeddedIntoUid, Is.EqualTo(victim));
            Assert.That(SEntMan.System<ActionBlockerSystem>().CanMove(victim));
        });
    }

    [Test]
    public async Task MissedRodIsOrdinaryAgain()
    {
        await Prepare();
        await InteractUsing(Rod);
        var bolt = await Shoot(At(10));
        await RunSeconds(3);

        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.HasComponent<CrossbowBoltComponent>(bolt), Is.False);
            Assert.That(SEntMan.HasComponent<EmbeddableProjectileComponent>(bolt), Is.False);
            Assert.That(SEntMan.System<SharedTransformSystem>().GetWorldPosition(bolt).X, Is.GreaterThan(4f));
        });

        await Pickup(SEntMan.GetNetEntity(bolt));
    }

    [Test]
    public async Task RodIsPulledOutOfWall()
    {
        await Prepare();
        var wall = await SpawnEntity("WallSolid", At(5));
        await InteractUsing(Rod);
        var bolt = await Shoot(At(5));
        await RunSeconds(2);
        Assert.That(SEntMan.GetComponent<EmbeddableProjectileComponent>(bolt).EmbeddedIntoUid, Is.EqualTo(wall));

        await Server.WaitPost(() => Transform.SetCoordinates(SPlayer, At(4)));
        await RunTicks(5);
        await DeleteHeldEntity();
        await Interact(bolt, SEntMan.GetComponent<TransformComponent>(bolt).Coordinates);
        Assert.That(HandSys.GetActiveItem((SPlayer, Hands)), Is.EqualTo(bolt));
    }

    [Test]
    public async Task PoweredShotPinsToWall()
    {
        await Prepare();
        var victim = await SpawnEntity("MobHuman", At(4));
        var wall = await SpawnEntity("WallSolid", At(8));
        await InteractUsing(Rod);
        await InteractUsing("PowerCellHigh");
        await InteractUsing("Telecrystal", 3);
        Assert.That(SEntMan.GetComponent<StackComponent>(HandSys.GetActiveItem((SPlayer, Hands))!.Value).Count, Is.EqualTo(2));

        var bodyType = SEntMan.GetComponent<PhysicsComponent>(victim).BodyType;
        var blocker = SEntMan.System<ActionBlockerSystem>();
        SEntMan.System<BatterySystem>().TryGetBatteryComponent(_crossbow, out var battery, out _);
        var charge = battery!.CurrentCharge;

        var bolt = await Shoot(At(8));
        await RunSeconds(3);

        Assert.Multiple(() =>
        {
            Assert.That(battery.CurrentCharge, Is.EqualTo(charge - 180f).Within(0.1f));
            Assert.That(SEntMan.GetComponent<DamageableComponent>(victim).Damage["Heat"].Float(), Is.GreaterThan(10f));
            Assert.That(SEntMan.GetComponent<EmbeddableProjectileComponent>(bolt).EmbeddedIntoUid, Is.EqualTo(wall));
            Assert.That(SEntMan.GetComponent<TransformComponent>(victim).ParentUid, Is.EqualTo(bolt));
            Assert.That(blocker.CanMove(victim), Is.False);
        });

        // The client agrees that the victim is stuck.
        Assert.That(CEntMan.System<ActionBlockerSystem>().CanMove(ToClient(victim)), Is.False);

        // Somebody comes up and pulls the bolt out.
        await Server.WaitPost(() => Transform.SetCoordinates(SPlayer, At(7)));
        await RunTicks(5);
        await DeleteHeldEntity();
        await Interact(victim, SEntMan.GetComponent<TransformComponent>(victim).Coordinates);

        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.HasComponent<ImpaledComponent>(victim), Is.False);
            Assert.That(SEntMan.GetComponent<TransformComponent>(victim).ParentUid, Is.EqualTo(MapData.Grid.Owner));
            Assert.That(SEntMan.GetComponent<PhysicsComponent>(victim).BodyType, Is.EqualTo(bodyType));
            Assert.That(blocker.CanMove(victim));
            Assert.That(HandSys.GetActiveItem((SPlayer, Hands)), Is.EqualTo(bolt));
        });
    }

    /// <summary>
    /// The client predicts picking up the bolt and must not hide the victim in the hand together with it.
    /// </summary>
    [Test]
    public async Task VictimStaysVisibleWhenBoltIsPulledOut()
    {
        await Prepare();
        var victim = await SpawnEntity("MobHuman", At(4));
        await SpawnEntity("WallSolid", At(8));
        await InteractUsing(Rod);
        await InteractUsing("PowerCellHigh");
        var bolt = await Shoot(At(8));
        await RunTicks(15);
        await RunSeconds(3);
        Assert.That(SEntMan.GetComponent<TransformComponent>(victim).ParentUid, Is.EqualTo(bolt));

        await Server.WaitPost(() => Transform.SetCoordinates(SPlayer, At(7)));
        await RunTicks(5);
        await DeleteHeldEntity();
        await Interact(victim, SEntMan.GetComponent<TransformComponent>(victim).Coordinates, awaitDoAfters: false);
        Assert.That(ActiveDoAfters.Count(), Is.EqualTo(1));

        var sprite = CEntMan.GetComponent<SpriteComponent>(ToClient(victim));
        var containers = CEntMan.System<ContainerSystem>();
        var hidden = 0;
        for (var i = 0; i < 150; i++)
        {
            await RunTicks(1);
            await Client.WaitPost(() =>
            {
                containers.FrameUpdate(0f);
                if (sprite.ContainerOccluded)
                    hidden++;
            });
        }

        Assert.Multiple(() =>
        {
            Assert.That(hidden, Is.Zero);
            Assert.That(HandSys.GetActiveItem((SPlayer, Hands)), Is.EqualTo(bolt));
            Assert.That(CEntMan.GetComponent<TransformComponent>(ToClient(victim)).ParentUid, Is.EqualTo(ToClient(MapData.Grid)));
        });
    }

    [Test]
    public async Task PoweredShotWithoutWallLetsGo()
    {
        await Prepare();
        var victim = await SpawnEntity("MobHuman", At(3));
        await InteractUsing(Rod);
        await InteractUsing("PowerCellHigh");
        var bolt = await Shoot(At(5));
        await RunSeconds(4);

        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.HasComponent<ImpaledComponent>(victim), Is.False);
            Assert.That(SEntMan.System<ActionBlockerSystem>().CanMove(victim));
            Assert.That(SEntMan.GetComponent<TransformComponent>(victim).ParentUid, Is.EqualTo(MapData.Grid.Owner));
            Assert.That(SEntMan.GetComponent<EmbeddableProjectileComponent>(bolt).EmbeddedIntoUid, Is.EqualTo(victim));
            Assert.That(SEntMan.System<SharedTransformSystem>().GetWorldPosition(victim).X, Is.GreaterThan(4f));
        });
    }

    /// <summary>
    /// The victim must never be deleted together with the bolt or the wall.
    /// </summary>
    [Test]
    [TestCase(true)]
    [TestCase(false)]
    public async Task VictimSurvivesDeletion(bool deleteBolt)
    {
        await Prepare();
        var victim = await SpawnEntity("MobHuman", At(4));
        var wall = await SpawnEntity("WallSolid", At(8));
        await InteractUsing(Rod);
        await InteractUsing("PowerCellHigh");
        var bolt = await Shoot(At(8));
        await RunSeconds(3);
        Assert.That(SEntMan.HasComponent<ImpaledComponent>(victim));

        await Delete(deleteBolt ? bolt : wall);
        await RunTicks(5);

        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.EntityExists(victim));
            Assert.That(SEntMan.HasComponent<ImpaledComponent>(victim), Is.False);
            Assert.That(SEntMan.System<ActionBlockerSystem>().CanMove(victim));
        });
    }
}
