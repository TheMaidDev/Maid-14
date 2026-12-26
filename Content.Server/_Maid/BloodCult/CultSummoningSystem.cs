using Content.Server.Chat.Systems;
using Content.Shared._Maid.BloodCult;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Timer = Robust.Shared.Timing.Timer;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class CultSummoningRuneComponent : Component
{
    public EntityUid? ActiveCult;
    public EntityUid? RitualAudio;
}

[RegisterComponent]
public sealed partial class BloodCultNarSieComponent : Component
{
}

public sealed class CultSummoningSystem : EntitySystem
{
    public static readonly EntProtoId Rune = "ApocalypseRune";
    private static readonly EntProtoId NarSie = "Narsie";
    private static readonly SoundSpecifier RitualMusic = new SoundPathSpecifier(
        "/Audio/_Maid/Override/White/Cult/40sec.ogg",
        AudioParams.Default.WithLoop(true).WithVolume(0.15f));
    private static readonly SoundSpecifier Arrived = new SoundPathSpecifier(
        "/Audio/_Maid/Override/White/Cult/finisheddraw.ogg");
    private const int RequiredParticipants = 10;

    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly BloodCultRuleSystem _cult = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultSummoningRuneComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<CultSummoningRuneComponent, CultSummonDoAfterEvent>(OnRitualFinished);
        SubscribeLocalEvent<CultSummoningRuneComponent, ComponentShutdown>(OnRuneRemoved);
        SubscribeLocalEvent<BloodCultNarSieComponent, MapInitEvent>(OnNarSieSpawned);
    }

    private void OnActivate(Entity<CultSummoningRuneComponent> rune, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !_cult.TryGetCult(args.User, out var cult))
            return;

        args.Handled = true;
        if (cult.Comp.SummoningRune is not null)
        {
            ShowHint(rune, args.User, "maid-blood-cult-ritual-already-started");
            return;
        }

        if (!_cult.CanSummon(cult))
        {
            ShowHint(rune, args.User, "maid-blood-cult-ritual-objectives-needed");
            return;
        }

        if (_cult.GetRitualParticipants(rune, cult).Count < RequiredParticipants)
        {
            ShowHint(rune, args.User, "maid-blood-cult-ritual-more-cultists");
            return;
        }

        var ritual = new DoAfterArgs(EntityManager, args.User, TimeSpan.FromSeconds(40),
            new CultSummonDoAfterEvent(), rune, target: rune)
        {
            BreakOnMove = true,
        };
        if (!_doAfter.TryStartDoAfter(ritual))
            return;

        cult.Comp.SummoningRune = rune;
        rune.Comp.ActiveCult = cult;
        rune.Comp.RitualAudio = _audio.PlayGlobal(RitualMusic, Filter.Broadcast(), false)?.Entity;
        Announce("maid-blood-cult-ritual-started");
    }

    private void OnRitualFinished(Entity<CultSummoningRuneComponent> rune, ref CultSummonDoAfterEvent args)
    {
        if (args.Handled || !StopRitual(rune, out var cult))
            return;

        args.Handled = true;
        if (args.Cancelled || !_cult.TryGetCult(args.User, out var invokerCult) || invokerCult.Owner != cult.Owner)
        {
            Announce("maid-blood-cult-ritual-interrupted");
            return;
        }

        SpawnAttachedTo(NarSie, Transform(rune).Coordinates);
        Announce("maid-blood-cult-ritual-complete", Arrived);
        _cult.CompleteSummoning(cult);
    }

    private void OnRuneRemoved(Entity<CultSummoningRuneComponent> rune, ref ComponentShutdown args)
    {
        if (StopRitual(rune, out _) && !TerminatingOrDeleted(rune.Owner))
            Announce("maid-blood-cult-ritual-interrupted");
    }

    private bool StopRitual(Entity<CultSummoningRuneComponent> rune, out Entity<BloodCultRuleComponent> cult)
    {
        cult = default;
        rune.Comp.RitualAudio = _audio.Stop(rune.Comp.RitualAudio);
        var activeCult = rune.Comp.ActiveCult;
        rune.Comp.ActiveCult = null;
        if (activeCult is not { } uid || !TryComp<BloodCultRuleComponent>(uid, out var component) ||
            component.SummoningRune != rune.Owner)
            return false;

        component.SummoningRune = null;
        cult = (uid, component);
        return true;
    }

    private void OnNarSieSpawned(Entity<BloodCultNarSieComponent> narSie, ref MapInitEvent args)
    {
        _appearance.SetData(narSie, BloodCultNarSieVisuals.Manifested, false);
        Timer.Spawn(TimeSpan.FromSeconds(6), () =>
        {
            if (!TerminatingOrDeleted(narSie.Owner))
                _appearance.SetData(narSie, BloodCultNarSieVisuals.Manifested, true);
        });
    }

    private void ShowHint(EntityUid rune, EntityUid user, string message)
    {
        _popup.PopupEntity(Loc.GetString(message), rune, user);
    }

    private void Announce(string message, SoundSpecifier? sound = null)
    {
        _chat.DispatchGlobalAnnouncement(Loc.GetString(message), Loc.GetString("maid-blood-cult-announcer"),
            playSound: sound != null, announcementSound: sound, colorOverride: Color.DarkRed);
    }
}
