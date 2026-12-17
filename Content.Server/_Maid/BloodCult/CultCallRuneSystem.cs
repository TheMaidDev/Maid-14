using System.Linq;
using Content.Server.Chat.Systems;
using Content.Shared._Maid.BloodCult;
using Content.Shared.ActionBlocker;
using Content.Shared.Chat;
using Content.Shared.Cuffs.Components;
using Content.Shared.Interaction;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;

namespace Content.Server._Maid.BloodCult;

[RegisterComponent]
public sealed partial class CultCallRuneComponent : Component
{
}

public sealed class CultCallRuneSystem : EntitySystem
{
    private static readonly SoundSpecifier Arrival = new SoundPathSpecifier("/Audio/_Maid/Override/White/Cult/veilin.ogg");
    private const int MinimumParticipants = 2;

    [Dependency] private readonly ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly BloodCultRuleSystem _cult = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly SharedContainerSystem _containers = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CultCallRuneComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<CultCallRuneComponent, CultRuneSummonMessage>(OnSummonSelected);
    }

    private void OnActivate(Entity<CultCallRuneComponent> rune, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !CanInvoke(args.User, rune, out var cult))
            return;

        args.Handled = true;
        var participants = _cult.GetRitualParticipants(rune, cult);
        if (participants.Count < MinimumParticipants)
        {
            _popup.PopupEntity(Loc.GetString("maid-cult-rune-summon-more-members"), rune, args.User);
            return;
        }

        var targets = _cult.GetCultMembers(cult).Where(member => !participants.Contains(member))
            .OrderBy(member => Name(member), StringComparer.CurrentCulture)
            .Select(member => new CultRuneSummonTarget(GetNetEntity(member), Name(member))).ToList();
        if (targets.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("maid-cult-rune-summon-no-targets"), rune, args.User);
            return;
        }

        _ui.SetUiState(rune.Owner, CultRuneUiKey.Summon, new CultRuneSummonState(targets));
        if (_ui.TryOpenUi(rune.Owner, CultRuneUiKey.Summon, args.User))
            _chat.TrySendInGameICMessage(
                args.User, "N'ath reth sh'yro eth d'rekkathnor!", InGameICChatType.Speak, hideChat: false);
    }

    private void OnSummonSelected(Entity<CultCallRuneComponent> rune, ref CultRuneSummonMessage args)
    {
        if (TryGetEntity(args.Target, out var target) && TrySummon(args.Actor, rune.Owner, target.Value))
            _ui.CloseUi(rune.Owner, CultRuneUiKey.Summon, args.Actor);
    }

    /// <summary>
    /// Moves an eligible cult member to the rune and plays the arrival sound.
    /// </summary>
    /// <returns>Whether the member was moved.</returns>
    public bool TrySummon(EntityUid user, Entity<CultCallRuneComponent?> rune, EntityUid target)
    {
        if (!Resolve(rune, ref rune.Comp) || !CanInvoke(user, rune, out var cult) ||
            TerminatingOrDeleted(target) || !_cult.TryGetCult(target, out var targetCult) ||
            targetCult.Owner != cult.Owner)
            return false;

        var participants = _cult.GetRitualParticipants(rune, cult);
        if (participants.Count < MinimumParticipants || participants.Contains(target))
            return false;

        if ((TryComp<CuffableComponent>(target, out var cuffs) && cuffs.CuffedHandCount > 0) ||
            (TryComp<PullableComponent>(target, out var pullable) && pullable.BeingPulled) ||
            _containers.IsEntityInContainer(target) || Transform(target).Anchored)
        {
            _popup.PopupEntity(Loc.GetString("maid-cult-rune-summon-restrained"), rune, user);
            return false;
        }

        var destination = Transform(rune.Owner).Coordinates;
        _transform.SetCoordinates(target, destination);
        _audio.PlayPvs(Arrival, destination);
        return true;
    }

    private bool CanInvoke(EntityUid user, EntityUid rune, out Entity<BloodCultRuleComponent> cult)
    {
        cult = default;
        return !TerminatingOrDeleted(rune) && _cult.TryGetCult(user, out cult) &&
            _actionBlocker.CanInteract(user, rune) && _interaction.InRangeUnobstructed(user, rune);
    }
}
