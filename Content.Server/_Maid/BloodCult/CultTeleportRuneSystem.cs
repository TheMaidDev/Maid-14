using Content.Server.Chat.Systems;
using Content.Shared._Maid.BloodCult;
using Content.Shared.ActionBlocker;
using Content.Shared.Chat;
using Content.Shared.Interaction;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map.Components;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class CultTeleportRuneComponent : Component
{
    [DataField]
    public float Range = 0.3f;

    public string Label = string.Empty;
}

public sealed class CultTeleportRuneSystem : EntitySystem
{
    private static readonly SoundSpecifier Arrival = new SoundPathSpecifier("/Audio/_Maid/Override/White/Cult/veilin.ogg");
    private static readonly SoundSpecifier Departure = new SoundPathSpecifier("/Audio/_Maid/Override/White/Cult/veilout.ogg");

    [Dependency] private readonly ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly PullingSystem _pulling = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultTeleportRuneComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<CultTeleportRuneComponent, CultRuneTravelMessage>(OnDestinationSelected);
    }

    private void OnActivate(Entity<CultTeleportRuneComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !CanInvoke(args.User, ent))
            return;

        args.Handled = true;
        var destinations = new List<CultRuneDestination>();
        var runes = EntityQueryEnumerator<CultTeleportRuneComponent>();
        while (runes.MoveNext(out var uid, out var rune))
        {
            if (uid == ent.Owner || TerminatingOrDeleted(uid))
                continue;

            var label = string.IsNullOrEmpty(rune.Label) ? Loc.GetString("maid-cult-rune-unnamed") : rune.Label;
            destinations.Add(new CultRuneDestination(GetNetEntity(uid), label));
        }

        if (destinations.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("maid-cult-rune-no-destination"), ent.Owner, args.User);
            return;
        }

        destinations.Sort((left, right) => StringComparer.CurrentCulture.Compare(left.Label, right.Label));
        _ui.SetUiState(ent.Owner, CultRuneUiKey.Teleport, new CultRuneTravelState(destinations));
        if (_ui.TryOpenUi(ent.Owner, CultRuneUiKey.Teleport, args.User))
            _chat.TrySendInGameICMessage(args.User, "Sas'so c'arta forbici!", InGameICChatType.Speak, hideChat: false);
    }

    private void OnDestinationSelected(Entity<CultTeleportRuneComponent> ent, ref CultRuneTravelMessage args)
    {
        if (TryGetEntity(args.Destination, out var destination) && TryTeleport(args.Actor, ent.Owner, destination.Value))
            _ui.CloseUi(ent.Owner, CultRuneUiKey.Teleport, args.Actor);
    }

    /// <summary>
    /// Attempts to travel from the origin rune to another teleport rune.
    /// </summary>
    /// <returns>Whether the teleport succeeded.</returns>
    public bool TryTeleport(EntityUid user, Entity<CultTeleportRuneComponent?> origin, EntityUid destination)
    {
        if (!CanInvoke(user, origin.Owner) || !Resolve(origin, ref origin.Comp) || origin.Owner == destination
            || !HasComp<CultTeleportRuneComponent>(destination) || TerminatingOrDeleted(destination)
            || MetaData(destination).EntityPaused)
        {
            return false;
        }

        var targets = _lookup.GetEntitiesInRange(origin.Owner, origin.Comp.Range, LookupFlags.Dynamic | LookupFlags.Sundries);
        // The invoker can move onto the rune before the broadphase catches up.
        if (_transform.GetMapCoordinates(user).InRange(_transform.GetMapCoordinates(origin.Owner), origin.Comp.Range))
            targets.Add(user);

        targets.RemoveWhere(uid => uid == origin.Owner || uid == destination || TerminatingOrDeleted(uid)
            || HasComp<MapGridComponent>(uid) || !TryComp<TransformComponent>(uid, out var transform) || transform.Anchored);
        if (targets.Count == 0)
            return false;

        var from = Transform(origin.Owner).Coordinates;
        var to = Transform(destination).Coordinates;
        foreach (var passenger in targets)
        {
            if (TryComp<PullableComponent>(passenger, out var pullable)
                && pullable.Puller is { } puller && !targets.Contains(puller))
            {
                _pulling.TryStopPull(passenger, pullable, ignoreGrab: true);
            }

            if (TryComp<PullerComponent>(passenger, out var pulls)
                && pulls.Pulling is { } pulling && !targets.Contains(pulling)
                && TryComp<PullableComponent>(pulling, out var other))
            {
                _pulling.TryStopPull(pulling, other, ignoreGrab: true);
            }
        }

        foreach (var passenger in targets)
            _transform.SetCoordinates(passenger, to);

        _audio.PlayPvs(Departure, from);
        _audio.PlayPvs(Arrival, to);
        return true;
    }

    private bool CanInvoke(EntityUid user, EntityUid rune)
    {
        return HasComp<BloodCultistComponent>(user) && !TerminatingOrDeleted(rune)
            && _actionBlocker.CanInteract(user, rune) && _interaction.InRangeUnobstructed(user, rune);
    }
}
