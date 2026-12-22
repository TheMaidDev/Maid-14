#nullable enable
using System.Linq;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Storage;

namespace Content.IntegrationTests.Tests._Maid;

public sealed class EmaggedDispenserTest : InteractionTest
{
    [Test]
    [TestCase("ChemDispenser", "JugNapalm", "JugToxin", "JugEpinephrine", "JugUltravasculine")]
    [TestCase("BoozeDispenser", "EmagDispenserJugAtomicBomb", "EmagDispenserJugEthanol", "EmagDispenserJugIron")]
    [TestCase("SodaDispenser", "EmagDispenserJugFourteenLoko", "EmagDispenserJugEphedrine", "EmagDispenserJugHistamine")]
    public async Task EmagAddsContainers(string dispenser, params string[] expected)
    {
        await SpawnTarget(dispenser);
        Assert.That(GetStored(), Has.None.Matches<string?>(id => expected.Contains(id)));

        await InteractUsing("Emag");
        Assert.That(GetStored(), Is.SupersetOf(expected));
    }

    private List<string?> GetStored()
    {
        return SEntMan.GetComponent<StorageComponent>(STarget!.Value).Container.ContainedEntities
            .Select(uid => SEntMan.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID)
            .ToList();
    }
}
