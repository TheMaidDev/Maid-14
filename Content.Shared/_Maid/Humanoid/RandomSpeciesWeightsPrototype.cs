using Robust.Shared.Prototypes;

namespace Content.Shared._Maid.Humanoid;

/// <summary>
///     Species weights for a new random character (lobby "create new character" and "randomize everything").
///     Only the prototype with id <see cref="MaidRandomProfile.SettingsId"/> is used.
/// </summary>
[Prototype]
public sealed partial class RandomSpeciesWeightsPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    ///     Species that gets a fixed share of all picks.
    /// </summary>
    [DataField]
    public string MainSpecies = "Human";

    /// <summary>
    ///     Share of picks that go to <see cref="MainSpecies"/> while it is enabled; the rest is split between
    ///     other round start species by <see cref="Weights"/>.
    /// </summary>
    [DataField]
    public float MainShare = 1f / 3f;

    /// <summary>
    ///     Weights of other species. Plain string ids, so a missing species is simply skipped.
    /// </summary>
    [DataField]
    public Dictionary<string, float> Weights = new();

    /// <summary>
    ///     Weight of a round start species missing from <see cref="Weights"/> (e.g. a newly enabled one).
    /// </summary>
    [DataField]
    public float DefaultWeight = 3f;
}
