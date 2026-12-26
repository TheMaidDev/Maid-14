using Content.Shared.Access.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.CriminalRecords;
using Content.Shared.CriminalRecords.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Security;
using Robust.Shared.Containers;

namespace Content.Server.CriminalRecords.Systems;

public sealed partial class CriminalRecordsConsoleSystem
{
    private const string CardSlot = "records_id";
    [Dependency] private readonly ItemSlotsSystem _cardSlots = default!;
    [Dependency] private readonly SharedHandsSystem _cardHands = default!;

    private bool ValidCard(EntityUid console, EntityUid card)
    {
        if (!HasComp<IdCardComponent>(card) || !TryComp<AccessReaderComponent>(console, out var reader))
            return false;

        var tags = _access.FindAccessTags(card);
        return tags.Contains("Security") && _access.AreAccessTagsAllowed(tags, reader);
    }

    private void Login(Entity<CriminalRecordsConsoleComponent> ent, ref RecordsLoginMessage msg)
    {
        var actor = msg.Actor;
        if (!_ui.IsUiOpen(ent.Owner, CriminalRecordsConsoleKey.Key, actor))
            return;

        if (ent.Comp.RecordsUser != null || !_cardSlots.TryGetSlot(ent.Owner, CardSlot, out var slot) || slot.HasItem)
        {
            _popup.PopupEntity(Loc.GetString("maid-records-busy"), ent, actor);
            return;
        }

        if (!_cardHands.TryGetActiveItem(actor, out var card) || !ValidCard(ent, card.Value))
        {
            _popup.PopupEntity(Loc.GetString("maid-records-denied"), ent, actor);
            return;
        }

        _cardSlots.SetLock(ent, slot, false);
        try
        {
            if (!_cardSlots.TryInsertFromHand(ent, slot, actor) || slot.Item != card)
                return;
        }
        finally
        {
            _cardSlots.SetLock(ent, slot, true);
        }

        ent.Comp.RecordsUser = actor;
        ent.Comp.RecordsCard = card;
        UpdateUserInterface(ent);
    }

    private bool Authorized(Entity<CriminalRecordsConsoleComponent> ent, EntityUid actor)
    {
        if (ent.Comp.RecordsUser != actor)
            return false;

        if (ent.Comp.RecordsCard is { } card && _ui.IsUiOpen(ent.Owner, CriminalRecordsConsoleKey.Key, actor)
            && _cardSlots.TryGetSlot(ent.Owner, CardSlot, out var slot) && slot.Item == card && ValidCard(ent, card))
            return true;

        EndSession(ent, actor);
        return false;
    }

    private void CardRemoved(EntityUid uid, CriminalRecordsConsoleComponent component, EntRemovedFromContainerMessage args)
    {
        if (component.RecordsCard == args.Entity && component.RecordsUser is { } actor)
            EndSession((uid, component), actor);
    }

    private void OnRecordsClosed(Entity<CriminalRecordsConsoleComponent> ent, ref BoundUIClosedEvent args)
    {
        EndSession(ent, args.Actor);
    }

    private void EndSession(Entity<CriminalRecordsConsoleComponent> ent, EntityUid actor)
    {
        if (ent.Comp.RecordsUser != actor)
            return;

        var card = ent.Comp.RecordsCard;
        ent.Comp.RecordsUser = null;
        ent.Comp.RecordsCard = null;
        ent.Comp.ActiveKey = null;
        ent.Comp.Filter = null;
        ent.Comp.FilterStatus = SecurityStatus.None;

        if (_ui.IsUiOpen(ent.Owner, CriminalRecordsConsoleKey.Key, actor))
            _ui.CloseUi(ent.Owner, CriminalRecordsConsoleKey.Key, actor);

        if (card == null || !_cardSlots.TryGetSlot(ent.Owner, CardSlot, out var slot) || slot.Item != card)
            return;

        _cardSlots.SetLock(ent, slot, false);
        try
        {
            _cardSlots.TryEjectToHands(ent, slot, TerminatingOrDeleted(actor) ? null : actor, doAfter: false);
        }
        finally
        {
            _cardSlots.SetLock(ent, slot, true);
        }
    }
}
