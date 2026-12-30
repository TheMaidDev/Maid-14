using Content.Server.Emp;
using Content.Server.Hands.Systems;
using Content.Shared._Maid.MagneticGloves;
using Content.Shared.Actions;
using Content.Shared.Clothing;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Toggleable;
using Robust.Shared.Timing;

namespace Content.Server._Maid.MagneticGloves;

/// <summary>
/// Switches magnetic gloves on and off and keeps items in the wearer's hands while they are on.
/// </summary>
public sealed class MagneticGlovesSystem : EntitySystem
{
    [Dependency] private readonly ClothingSystem _clothing = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedItemSystem _item = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MagneticGlovesComponent, GetItemActionsEvent>(OnGetActions);
        SubscribeLocalEvent<MagneticGlovesComponent, ToggleMagneticGlovesEvent>(OnToggle);
        SubscribeLocalEvent<MagneticGlovesComponent, ClothingGotUnequippedEvent>(OnUnequipped);
        SubscribeLocalEvent<MagneticGlovesComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<MagneticGlovesComponent, EmpPulseEvent>(OnEmp);

        SubscribeLocalEvent<MagneticGripComponent, DropHandItemsEvent>(OnDropItems, before: [typeof(HandsSystem)]);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<MagneticGlovesComponent>();
        while (query.MoveNext(out var uid, out var gloves))
        {
            if (gloves.Enabled && _timing.CurTime >= gloves.ActiveUntil)
                SetEnabled((uid, gloves), Transform(uid).ParentUid, false);
        }
    }

    private void OnGetActions(Entity<MagneticGlovesComponent> ent, ref GetItemActionsEvent args)
    {
        if (args.SlotFlags is { } slots && slots.HasFlag(SlotFlags.GLOVES))
            args.AddAction(ref ent.Comp.ActionEntity, ent.Comp.Action);
    }

    private void OnToggle(Entity<MagneticGlovesComponent> ent, ref ToggleMagneticGlovesEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (!ent.Comp.Enabled && _timing.CurTime < ent.Comp.ReadyAt)
        {
            _popup.PopupEntity(Loc.GetString("magnetic-gloves-not-ready"), args.Performer, args.Performer);
            return;
        }

        SetEnabled(ent, args.Performer, !ent.Comp.Enabled);
    }

    private void OnUnequipped(Entity<MagneticGlovesComponent> ent, ref ClothingGotUnequippedEvent args)
    {
        if (ent.Comp.Enabled)
            SetEnabled(ent, args.Wearer, false);
    }

    private void OnEmp(Entity<MagneticGlovesComponent> ent, ref EmpPulseEvent args)
    {
        if (!ent.Comp.Enabled)
            return;

        args.Affected = true;
        SetEnabled(ent, Transform(ent).ParentUid, false);
    }

    private void OnExamined(Entity<MagneticGlovesComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var now = _timing.CurTime;
        if (ent.Comp.Enabled)
            args.PushMarkup(Loc.GetString("magnetic-gloves-examine-enabled", ("seconds", SecondsLeft(ent.Comp.ActiveUntil))));
        else if (now < ent.Comp.ReadyAt)
            args.PushMarkup(Loc.GetString("magnetic-gloves-examine-cooldown", ("seconds", SecondsLeft(ent.Comp.ReadyAt))));
        else
            args.PushMarkup(Loc.GetString("magnetic-gloves-examine-ready"));
    }

    private void OnDropItems(Entity<MagneticGripComponent> ent, ref DropHandItemsEvent args)
    {
        args.Handled = true;
    }

    private int SecondsLeft(TimeSpan until)
    {
        return (int) Math.Ceiling((until - _timing.CurTime).TotalSeconds);
    }

    private void SetEnabled(Entity<MagneticGlovesComponent> ent, EntityUid wearer, bool enabled)
    {
        ent.Comp.Enabled = enabled;

        if (enabled)
        {
            ent.Comp.ActiveUntil = _timing.CurTime + ent.Comp.ActiveTime;

            var grip = EnsureComp<MagneticGripComponent>(wearer);
            grip.PreventTheft = ent.Comp.Advanced;
            Dirty(wearer, grip);
        }
        else
        {
            ent.Comp.ReadyAt = _timing.CurTime + ent.Comp.Cooldown;
            RemComp<MagneticGripComponent>(wearer);
        }

        Dirty(ent);

        _actions.SetToggled(ent.Comp.ActionEntity, enabled);
        _popup.PopupEntity(Loc.GetString(enabled ? "magnetic-gloves-enabled" : "magnetic-gloves-disabled"), wearer, wearer);

        var prefix = enabled ? "on" : null;
        _item.SetHeldPrefix(ent, prefix);
        _clothing.SetEquippedPrefix(ent, prefix);
        _appearance.SetData(ent, ToggleableVisuals.Enabled, enabled);
    }
}
