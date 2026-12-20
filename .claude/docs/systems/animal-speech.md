# Animal speech

Maid rules on top of the Einstein Engines language system: animal languages are understood by nobody, and animals understand the common language but cannot speak it without cognizine. Code: `Content.Shared/_Maid/Language` (settings prototype, `AnimalLanguageSystem`), `Content.Server/_Maid/Language/AnimalSpeechSystem`. Data: `Resources/Prototypes/_Maid/Language`.

## Settings
- `AnimalLanguagesPrototype` (kind `animalLanguages`); only the prototype with id `AnimalLanguageSystem.SettingsId` is read. `languages` is a list of plain string ids: ids with no `language` prototype are skipped, so the list survives a fork's languages being removed. `common` is the language animals understand (default `TauCetiBasic`). `changelingRole` and `changelingCommonBodies` describe the changeling exception below.
- `AnimalLanguageSystem` (shared) caches the set of existing animal language ids and rebuilds it on prototype reload. If the settings prototype is missing, every rule is off.

## Who understands what
- `SharedLanguageSystem.CanUnderstand` returns false for an animal language before any other check (marked `MAID animal speech`). This overrides `UniversalLanguageSpeakerComponent` (ghosts, admins, wizards) and Psychomantic: nobody, including the speaker and other animals of the same kind, understands animal speech. Chat, radio and TTS all pick the obfuscated text per listener through `CanUnderstand`, so they follow automatically.
- `AnimalSpeechSystem` handles `DetermineEntityLanguagesEvent` on `LanguageSpeakerComponent`, ordered after `TranslatorSystem`, `TranslatorImplantSystem`, `LanguageSystem` (universal speakers) and `ZombieSystem`. It removes animal languages from the understood set (so translators and implants cannot add them back) and, for an animal, adds `common` to the understood set.
- "Animal" means: the entity's `LanguageKnowledgeComponent.SpokenLanguages` contains an animal language and does not contain `common`. Entities that speak `common` intrinsically (syndicate monkeys and kobolds, chaplain familiars through partials) or speak no animal language (xenomorphs, slimes, ghouls) are not animals, and the rules below leave them alone.

## Taking control, cognizine, polymorph
- `SharedMindSystem.MakeSentient` (ghost roles, random sentience) writes `common` straight into the cached `LanguageSpeakerComponent` lists when the entity knows at most one language. On `MindAddedMessage` an animal's languages are recalculated, which drops that free `common`. Non-animals keep it.
- Cognizine (`ExecuteEntityEffectEvent<MakeSentient>`): `EntityEffectSystem` adds `common` to the entity's `LanguageKnowledgeComponent`, so it stops being an animal. `AnimalSpeechSystem` runs after it and switches the current language to `common` when the entity also speaks an animal language.
- Polymorph copies `LanguageKnowledge`/`LanguageSpeaker` from the old body (`PolymorphConfiguration.ComponentsToTransfer`). On `PolymorphedEvent` (non-revert, handled on the new entity) the knowledge is reset to the new body's prototype knowledge when that prototype is an animal, so a polymorphed player speaks only the animal's language and understands `common`. Revert restores the old body untouched.
- Changeling exception: when the mind has a role entity whose prototype id is `changelingRole` and the body prototype is in `changelingCommonBodies`, the polymorph reset is skipped (lesser form keeps the human languages), and a changeling mind entering such an animal body (hatching from an egg) gets `common` added to its knowledge and selected. The last-resort headcrab is not in the list; a partial gives it knowledge that speaks `Hissing` and understands `common`.

## Admin logs
`AnimalSpeechSystem.LogText` returns the obfuscated text for an animal language. `ChatSystem` (say, whisper) and `RadioSystem` pass logged messages through it, so admin logs show animal speech the way players see it.

## Prototype changes
`Resources/Prototypes/_Maid/Language/animal_speech.partial.yml` holds the partials:
- the animal translator and the Cheval implanter are removed from the `AdvancedTranslation` technology and the translator lathe packs;
- animal languages are removed from `LibrarianTranslatorImplant`;
- the rat king and his servants are moved to the `RatTongue` language, and the space dragon, rift carps and rift sharks to `DragonPack`. Both languages are defined next to the settings and are not animal languages, so only these mobs understand each other;
- the syndicate monkeys, syndicate kobolds and chaplain familiars get `common` as a spoken language;
- the changeling headcrab gets its language knowledge.

## Tests
`Content.IntegrationTests/Tests/_Maid/AnimalSpeechTest` covers the rules above.
