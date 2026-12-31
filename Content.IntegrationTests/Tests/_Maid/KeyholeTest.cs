#nullable enable
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared._Maid.Keyhole;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class KeyholeTest : InteractionTest
{
    private bool Locked => Comp<KeyholeComponent>().Locked;

    private DoorState State => Comp<DoorComponent>().State;

    private async Task<NetEntity> MakeKey()
    {
        return SEntMan.GetNetEntity(await SpawnEntity("KeyMetal", SEntMan.GetCoordinates(PlayerCoords)));
    }

    /// <summary>
    /// Uses the item in the hand and puts it away.
    /// </summary>
    private async Task UseKey(NetEntity key)
    {
        await Pickup(key, deleteHeld: false);
        await Interact();
        await Drop();
    }

    [Test]
    [TestCase("MetalDoor")]
    [TestCase("WoodDoor")]
    [TestCase("PaperDoor")]
    public async Task DoorIsLockedWithFirstKey(string door)
    {
        await SpawnTarget(door);
        var key = await MakeKey();
        var other = await MakeKey();
        Assert.That(SEntMan.GetComponent<KeyComponent>(ToServer(key)).FormId, Is.Not.EqualTo(SEntMan.GetComponent<KeyComponent>(ToServer(other)).FormId));

        await UseKey(key);
        Assert.That(Locked);

        // Neither a bare hand nor a crowbar nor another key opens it.
        await Activate();
        await RunSeconds(3);
        Assert.That(State, Is.EqualTo(DoorState.Closed));

        await InteractUsing(Pry);
        await DeleteHeldEntity();
        await RunSeconds(3);
        Assert.That(State, Is.EqualTo(DoorState.Closed));

        await UseKey(other);
        Assert.That(Locked);

        await UseKey(key);
        Assert.That(Locked, Is.False);

        await Activate();
        await RunSeconds(3);
        Assert.That(State, Is.EqualTo(DoorState.Open));
    }

    [Test]
    public async Task LockedDoorIsNotTakenApart()
    {
        await SpawnTarget("MetalDoor");
        var key = await MakeKey();
        await UseKey(key);
        await InteractUsing(Screw);
        await InteractUsing(Wrench);
        await InteractUsing(Weld);
        AssertPrototype("MetalDoor");
        AssertAnchored();
        Assert.That(Locked);
    }

    /// <summary>
    /// The door is locked while someone is already taking it apart: the work must not finish.
    /// </summary>
    [Test]
    public async Task DoorLockedDuringDeconstructionStays()
    {
        await SpawnTarget("MetalDoor");
        await InteractUsing(Wrench, awaitDoAfters: false);

        await Server.WaitPost(() => Comp<KeyholeComponent>().Locked = true);
        await AwaitDoAfters();
        await RunTicks(5);

        AssertPrototype("MetalDoor");
        AssertAnchored();
    }

    [Test]
    public async Task FormCopiesKey()
    {
        var key = await MakeKey();
        var copy = await MakeKey();

        await SpawnTarget("KeyForm");
        await UseKey(key);
        await UseKey(copy);
        await Delete(STarget!.Value);

        Assert.That(SEntMan.GetComponent<KeyComponent>(ToServer(copy)).FormId, Is.EqualTo(SEntMan.GetComponent<KeyComponent>(ToServer(key)).FormId));

        await SpawnTarget("MetalDoor");
        await UseKey(key);
        Assert.That(Locked);
        await UseKey(copy);
        Assert.That(Locked, Is.False);
    }
}
