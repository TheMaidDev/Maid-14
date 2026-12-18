using System.Linq;
using Content.Server.Chat.Systems;
using Content.Shared._Maid.BloodCult;
using Content.Shared.ActionBlocker;
using Content.Shared.Body.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class CultRuneDaggerComponent : Component
{
    [DataField(required: true)]
    public List<EntProtoId> RunePrototypes = new();
}

[RegisterComponent]
public sealed partial class CultRuneComponent : Component
{
}

public sealed class CultRuneScribingSystem : EntitySystem
{
    private static readonly SoundSpecifier DrawSound = new SoundPathSpecifier(
        "/Audio/_Maid/Override/White/Cult/butcher.ogg", AudioParams.Default.WithMaxDistance(2f));
    private static readonly SoundSpecifier FinishSound = new SoundPathSpecifier(
        "/Audio/_Maid/Override/White/Cult/blood.ogg", AudioParams.Default.WithMaxDistance(2f));

    private static readonly SoundSpecifier ApocalypseDrawingSound = new SoundPathSpecifier(
        "/Audio/_Maid/Override/White/Cult/startdraw.ogg");

    [Dependency] private readonly ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedBloodstreamSystem _blood = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly CultEmpowermentSystem _empowerment = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly SharedMapSystem _maps = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultRuneDaggerComponent, UseInHandEvent>(OnUseDagger);
        SubscribeLocalEvent<CultRuneDaggerComponent, CultRuneDrawMessage>(OnDrawSelected);
        SubscribeLocalEvent<CultRuneDaggerComponent, CultRuneDrawDoAfterEvent>(OnDrawFinished);
        SubscribeLocalEvent<CultRuneComponent, InteractUsingEvent>(OnEraseRune);
        SubscribeLocalEvent<CultRuneComponent, CultRuneEraseDoAfterEvent>(OnEraseFinished);
    }

    private void OnUseDagger(Entity<CultRuneDaggerComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !CanUseDagger(args.User, ent))
            return;

        args.Handled = true;
        var options = ent.Comp.RunePrototypes.Select(rune =>
        {
            var prototype = _prototypes.Index(rune);
            var needsLabel = prototype.TryComp(out CultTeleportRuneComponent? _, EntityManager.ComponentFactory);
            return new CultRuneOption(rune, prototype.Name, needsLabel);
        }).ToList();
        _ui.SetUiState(ent.Owner, CultRuneUiKey.Draw, new CultRuneDrawState(options));
        _ui.TryOpenUi(ent.Owner, CultRuneUiKey.Draw, args.User);
    }

    private void OnDrawSelected(Entity<CultRuneDaggerComponent> ent, ref CultRuneDrawMessage args)
    {
        if (TryDraw(args.Actor, ent.Owner, args.Rune, args.Label))
            _ui.CloseUi(ent.Owner, CultRuneUiKey.Draw, args.Actor);
    }

    /// <summary>
    /// Starts the timed action to draw an allowed rune with the ritual dagger.
    /// </summary>
    /// <returns>Whether the timed action started.</returns>
    public bool TryDraw(EntityUid user, Entity<CultRuneDaggerComponent?> dagger, EntProtoId rune, string? label)
    {
        if (!CanUseDagger(user, dagger) || !Resolve(dagger, ref dagger.Comp)
            || !dagger.Comp.RunePrototypes.Contains(rune))
        {
            return false;
        }

        if (!TryGetRuneCoordinates(user, out _))
        {
            _popup.PopupEntity(Loc.GetString("maid-cult-rune-needs-floor"), user, user);
            return false;
        }

        var name = CleanLabel(label);
        var apocalypse = rune == CultSummoningSystem.Rune;
        var duration = apocalypse ? 120 : _empowerment.IsEmpowered(user) ? 2 : 4;
        var action = new DoAfterArgs(EntityManager, user, TimeSpan.FromSeconds(duration),
            new CultRuneDrawDoAfterEvent(rune, name), dagger.Owner, used: dagger.Owner)
        {
            NeedHand = true,
            BreakOnHandChange = true,
            BreakOnMove = true,
        };
        if (!_doAfter.TryStartDoAfter(action))
            return false;

        if (apocalypse)
            _chat.DispatchGlobalAnnouncement(Loc.GetString("maid-blood-cult-ritual-drawing"),
                Loc.GetString("maid-blood-cult-announcer"), announcementSound: ApocalypseDrawingSound,
                colorOverride: Color.DarkRed);

        _audio.PlayPvs(DrawSound, user);
        return true;
    }

    private void OnDrawFinished(Entity<CultRuneDaggerComponent> ent, ref CultRuneDrawDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !CanUseDagger(args.User, ent)
            || !ent.Comp.RunePrototypes.Contains(args.Rune)
            || !TryGetRuneCoordinates(args.User, out var location)
            || !_blood.TryModifyBloodLevel(args.User, _empowerment.IsEmpowered(args.User) ? -5 : -10))
        {
            return;
        }

        args.Handled = true;
        var rune = SpawnAttachedTo(args.Rune, location);
        if (TryComp<CultTeleportRuneComponent>(rune, out var teleport))
            teleport.Label = args.Label;

        _audio.PlayPvs(FinishSound, args.User);
    }

    private void OnEraseRune(Entity<CultRuneComponent> rune, ref InteractUsingEvent args)
    {
        if (args.Handled || !CanUseDagger(args.User, args.Used) || !_interaction.InRangeUnobstructed(args.User, rune.Owner))
            return;

        var duration = _empowerment.IsEmpowered(args.User) ? 1 : 3;
        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, TimeSpan.FromSeconds(duration),
            new CultRuneEraseDoAfterEvent(), rune.Owner, target: rune.Owner, used: args.Used)
        {
            NeedHand = true,
            BreakOnHandChange = true,
            BreakOnMove = true,
        });
    }

    private void OnEraseFinished(Entity<CultRuneComponent> rune, ref CultRuneEraseDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Used is not { } dagger
            || !CanUseDagger(args.User, dagger) || !_interaction.InRangeUnobstructed(args.User, rune.Owner))
        {
            return;
        }

        args.Handled = true;
        QueueDel(rune.Owner);
        _popup.PopupEntity(Loc.GetString("maid-cult-rune-erased"), args.User, args.User);
    }

    private bool CanUseDagger(EntityUid user, EntityUid dagger)
    {
        return HasComp<BloodCultistComponent>(user) && HasComp<CultRuneDaggerComponent>(dagger)
            && _hands.IsHolding(user, dagger) && _actionBlocker.CanInteract(user, dagger);
    }

    private bool TryGetRuneCoordinates(EntityUid user, out EntityCoordinates coordinates)
    {
        coordinates = default;
        var transform = Transform(user);
        if (transform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var gridComp)
            || !_maps.TryGetTileRef(grid, gridComp, transform.Coordinates, out var tile) || tile.Tile.IsEmpty)
        {
            return false;
        }

        coordinates = _maps.GridTileToLocal(grid, gridComp, tile.GridIndices);
        return true;
    }

    private static string CleanLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label))
            return string.Empty;

        const int limit = 18;
        var trimmed = label.Trim().ReplaceLineEndings(" ");
        if (trimmed.Length <= limit)
            return trimmed;

        return trimmed[..(char.IsHighSurrogate(trimmed[limit - 1]) ? limit - 1 : limit)];
    }
}
