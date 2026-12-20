using Content.Server._EinsteinEngines.Language;
using Content.Server.EntityEffects;
using Content.Server.Zombies;
using Content.Shared._EinsteinEngines.Language;
using Content.Shared._EinsteinEngines.Language.Components;
using Content.Shared._EinsteinEngines.Language.Events;
using Content.Shared._Maid.Language;
using Content.Shared.EntityEffects;
using Content.Shared.EntityEffects.Effects;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Polymorph;
using Robust.Shared.Prototypes;

namespace Content.Server._Maid.Language;

/// <summary>
///     Animal speech rules:
///     <list type="bullet">
///         <item>Nobody understands animal languages (see <see cref="AnimalLanguageSystem"/>), so they are removed
///         from everyone's understood languages, including the ones given by translators and implants.</item>
///         <item>An animal (speaks an animal language and not the common one) understands the common language,
///         but cannot speak it until it gets cognizine.</item>
///         <item>A player taking over an animal does not get the common language for free.</item>
///         <item>A player polymorphed into an animal speaks that animal's language.</item>
///         <item>A changeling in one of the configured bodies (lesser form) keeps the common language.</item>
///     </list>
/// </summary>
public sealed class AnimalSpeechSystem : EntitySystem
{
    [Dependency] private readonly AnimalLanguageSystem _animal = default!;
    [Dependency] private readonly LanguageSystem _language = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IComponentFactory _factory = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LanguageSpeakerComponent, DetermineEntityLanguagesEvent>(OnDetermineLanguages,
            after: [typeof(TranslatorSystem), typeof(TranslatorImplantSystem), typeof(LanguageSystem), typeof(ZombieSystem)]);
        SubscribeLocalEvent<LanguageSpeakerComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<LanguageSpeakerComponent, PolymorphedEvent>(OnPolymorphed);
        SubscribeLocalEvent<ExecuteEntityEffectEvent<MakeSentient>>(OnMakeSentient,
            after: [typeof(EntityEffectSystem)]);
    }

    /// <summary>
    ///     Animal = intrinsically speaks an animal language, but not the common one.
    /// </summary>
    public bool IsAnimal(EntityUid uid)
    {
        if (_animal.Settings is not { } settings || !TryComp<LanguageKnowledgeComponent>(uid, out var knowledge))
            return false;

        return IsAnimal(knowledge.SpokenLanguages, settings);
    }

    private bool IsAnimal(List<ProtoId<LanguagePrototype>> spoken, AnimalLanguagesPrototype settings)
    {
        return !spoken.Contains(settings.Common) && _animal.AnyAnimalLanguage(spoken);
    }

    /// <summary>
    ///     Text for admin logs: animal speech is logged the same way everyone hears it.
    /// </summary>
    public string LogText(string message, LanguagePrototype language)
    {
        return _animal.IsAnimalLanguage(language.ID) ? _language.ObfuscateSpeech(message, language) : message;
    }

    private void OnDetermineLanguages(Entity<LanguageSpeakerComponent> ent, ref DetermineEntityLanguagesEvent args)
    {
        if (_animal.Settings is not { } settings)
            return;

        args.UnderstoodLanguages.RemoveWhere(language => _animal.IsAnimalLanguage(language));

        if (IsAnimal(ent))
            args.UnderstoodLanguages.Add(settings.Common);
    }

    private void OnMindAdded(Entity<LanguageSpeakerComponent> ent, ref MindAddedMessage args)
    {
        if (_animal.Settings is not { } settings || !IsAnimal(ent))
            return;

        // A changeling hatched as a monkey keeps talking.
        if (IsChangelingCommonBody(ent, args.Mind, settings))
        {
            GiveCommon(ent, settings);
            return;
        }

        // Ghost role takeovers call MakeSentient, which writes the common language straight into the cached lists.
        // Recalculating drops it again.
        _language.UpdateEntityLanguages(ent.Owner);
    }

    private void OnPolymorphed(Entity<LanguageSpeakerComponent> ent, ref PolymorphedEvent args)
    {
        // Raised on both entities; handle it once, on the new body.
        if (args.IsRevert || ent.Owner != args.NewEntity || _animal.Settings is not { } settings)
            return;

        if (MetaData(args.NewEntity).EntityPrototype is not { } proto
            || !proto.TryGetComponent<LanguageKnowledgeComponent>(out var protoKnowledge, _factory)
            || !IsAnimal(protoKnowledge.SpokenLanguages, settings))
            return;

        // Polymorph copies the old body's languages. A changeling in its lesser form keeps them.
        if (_mind.TryGetMind(args.NewEntity, out var mindId, out _)
            && IsChangelingCommonBody(args.NewEntity, mindId, settings))
            return;

        var knowledge = EnsureComp<LanguageKnowledgeComponent>(args.NewEntity);
        knowledge.SpokenLanguages = new(protoKnowledge.SpokenLanguages);
        knowledge.UnderstoodLanguages = new(protoKnowledge.UnderstoodLanguages);
        _language.UpdateEntityLanguages(args.NewEntity);
        _language.EnsureValidLanguage(args.NewEntity);
    }

    private void OnMakeSentient(ref ExecuteEntityEffectEvent<MakeSentient> args)
    {
        // Cognizine has just taught the common language; an animal switches to it right away.
        var uid = args.Args.TargetEntity;
        if (_animal.Settings is not { } settings
            || !TryComp<LanguageKnowledgeComponent>(uid, out var knowledge)
            || !_animal.AnyAnimalLanguage(knowledge.SpokenLanguages)
            || !knowledge.SpokenLanguages.Contains(settings.Common))
            return;

        _language.SetLanguage(uid, settings.Common);
    }

    private bool IsChangelingCommonBody(EntityUid body, EntityUid mindId, AnimalLanguagesPrototype settings)
    {
        if (MetaData(body).EntityPrototype is not { } proto || !settings.ChangelingCommonBodies.Contains(proto.ID))
            return false;

        if (!TryComp<MindComponent>(mindId, out var mind))
            return false;

        foreach (var role in mind.MindRoles)
        {
            if (MetaData(role).EntityPrototype?.ID == settings.ChangelingRole)
                return true;
        }

        return false;
    }

    private void GiveCommon(EntityUid uid, AnimalLanguagesPrototype settings)
    {
        var knowledge = EnsureComp<LanguageKnowledgeComponent>(uid);
        if (!knowledge.SpokenLanguages.Contains(settings.Common))
            knowledge.SpokenLanguages.Insert(0, settings.Common);
        if (!knowledge.UnderstoodLanguages.Contains(settings.Common))
            knowledge.UnderstoodLanguages.Add(settings.Common);

        _language.UpdateEntityLanguages(uid);
        _language.SetLanguage(uid, settings.Common);
    }
}
