using Content.Shared._EinsteinEngines.Language;
using Robust.Shared.Prototypes;

namespace Content.Shared._Maid.Language;

/// <summary>
///     Settings of animal speech: which languages are animal ones (understood by nobody),
///     and which bodies keep the common language when controlled by a changeling.
///     Only the prototype with id <see cref="AnimalLanguageSystem.SettingsId"/> is used.
/// </summary>
[Prototype]
public sealed partial class AnimalLanguagesPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    ///     Animal language ids. Plain strings, so a language that does not exist (e.g. removed together
    ///     with the fork that added it) is simply skipped.
    /// </summary>
    [DataField]
    public List<string> Languages = new();

    /// <summary>
    ///     The language animals understand, and speak after cognizine.
    /// </summary>
    [DataField]
    public ProtoId<LanguagePrototype> Common = "TauCetiBasic";

    /// <summary>
    ///     Mind role prototype that marks a changeling.
    /// </summary>
    [DataField]
    public string ChangelingRole = "MindRoleChangeling";

    /// <summary>
    ///     Animal bodies in which a changeling still speaks and understands the common language.
    /// </summary>
    [DataField]
    public List<string> ChangelingCommonBodies = new();
}
