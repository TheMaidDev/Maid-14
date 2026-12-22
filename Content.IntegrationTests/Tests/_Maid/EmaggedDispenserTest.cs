#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.Goobstation.Server.Chemistry.Components;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Storage;
using Robust.Shared.GameObjects;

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

    [Test]
    public async Task EmagAddsEnergyReagents()
    {
        string[] expected = ["Napalm", "Toxin", "Epinephrine", "Ultravasculine"];

        await SpawnTarget("EnergyChemDispenser");
        var dispenser = SEntMan.GetComponent<EnergyReagentDispenserComponent>(STarget!.Value);
        Assert.That(dispenser.Reagents.Keys, Has.None.Matches<string>(id => expected.Contains(id)));

        await InteractUsing("Emag");
        Assert.That(dispenser.Reagents.Keys, Is.SupersetOf(expected));
    }

    private List<string?> GetStored()
    {
        return SEntMan.GetComponent<StorageComponent>(STarget!.Value).Container.ContainedEntities
            .Select(uid => SEntMan.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID)
            .ToList();
    }
}
