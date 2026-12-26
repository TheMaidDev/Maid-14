using Content.Shared._EinsteinEngines.Language;
using Robust.Shared.Prototypes;

namespace Content.Shared._Maid.Language;

/// <summary>
///     Knows which languages are animal ones. Animal speech is understood by nobody:
///     not by other animals, not by the speaker itself, not even by universal listeners (ghosts, admins).
/// </summary>
public sealed class AnimalLanguageSystem : EntitySystem
{
    public const string SettingsId = "Default";

    [Dependency] private readonly IPrototypeManager _proto = default!;

    private readonly HashSet<string> _animalLanguages = new();

    /// <summary>
    ///     Current settings, or null if the settings prototype is missing.
    /// </summary>
    public AnimalLanguagesPrototype? Settings { get; private set; }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        Reload();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<AnimalLanguagesPrototype>() || args.WasModified<LanguagePrototype>())
            Reload();
    }

    private void Reload()
    {
        _animalLanguages.Clear();
        Settings = _proto.TryIndex<AnimalLanguagesPrototype>(SettingsId, out var settings) ? settings : null;
        if (Settings == null)
            return;

        foreach (var id in Settings.Languages)
        {
            if (_proto.HasIndex<LanguagePrototype>(id))
                _animalLanguages.Add(id);
        }
    }

    public bool IsAnimalLanguage(string language)
    {
        return _animalLanguages.Contains(language);
    }

    public bool AnyAnimalLanguage(IEnumerable<ProtoId<LanguagePrototype>> languages)
    {
        foreach (var language in languages)
        {
            if (IsAnimalLanguage(language))
                return true;
        }

        return false;
    }
}
