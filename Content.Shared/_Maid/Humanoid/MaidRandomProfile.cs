using System.Linq;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Robust.Shared.Prototypes;
using Content.Shared.Random.Helpers;
using Robust.Shared.Random;

namespace Content.Shared._Maid.Humanoid;

/// <summary>
///     Random character with weighted species (see <see cref="RandomSpeciesWeightsPrototype"/>).
///     Only round start species are picked; without settings or species it falls back to
///     <see cref="HumanoidCharacterProfile.Random"/>.
/// </summary>
public static class MaidRandomProfile
{
    public const string SettingsId = "Default";

    public static HumanoidCharacterProfile Random()
    {
        var proto = IoCManager.Resolve<IPrototypeManager>();
        var random = IoCManager.Resolve<IRobustRandom>();

        var species = PickSpecies(proto, random);
        return species == null
            ? HumanoidCharacterProfile.Random()
            : HumanoidCharacterProfile.RandomWithSpecies(species);
    }

    public static string? PickSpecies(IPrototypeManager proto, IRobustRandom random)
    {
        if (!proto.TryIndex<RandomSpeciesWeightsPrototype>(SettingsId, out var settings))
            return null;

        var enabled = proto.EnumeratePrototypes<SpeciesPrototype>()
            .Where(s => s.RoundStart)
            .Select(s => s.ID)
            .ToList();

        var mainEnabled = enabled.Remove(settings.MainSpecies);

        var weighted = new Dictionary<string, float>();
        foreach (var id in enabled)
        {
            var weight = settings.Weights.GetValueOrDefault(id, settings.DefaultWeight);
            if (weight > 0)
                weighted[id] = weight;
        }

        if (mainEnabled && (weighted.Count == 0 || random.Prob(settings.MainShare)))
            return settings.MainSpecies;

        return weighted.Count == 0 ? null : random.Pick(weighted);
    }
}
