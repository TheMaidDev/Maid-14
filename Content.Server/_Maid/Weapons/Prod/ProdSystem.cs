using System.Linq;
using Content.Server.Emp;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared._Maid.Weapons.Prod;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Events;
using Content.Shared.Examine;
using Content.Shared.Item;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Item.ItemToggle.Components;
using Robust.Shared.Containers;

namespace Content.Server._Maid.Weapons.Prod;

public sealed class ProdSystem : EntitySystem
{
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly BatterySystem _battery = default!;
    [Dependency] private readonly SharedItemSystem _item = default!;
    [Dependency] private readonly ItemToggleSystem _toggle = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ProdComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ProdComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<ProdComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<ProdComponent, ItemToggleActivateAttemptEvent>(OnActivateAttempt);
        SubscribeLocalEvent<ProdComponent, ItemToggledEvent>(OnToggled);
        SubscribeLocalEvent<ProdComponent, StaminaDamageOnHitAttemptEvent>(OnHitAttempt);
        SubscribeLocalEvent<ProdComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<ProdComponent, EmpPulseEvent>(OnEmp);
    }

    private void OnMapInit(Entity<ProdComponent> ent, ref MapInitEvent args)
    {
        UpdateVisuals(ent);
    }

    private void OnInserted(Entity<ProdComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        OnCellChanged(ent);
    }

    private void OnRemoved(Entity<ProdComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        OnCellChanged(ent);
    }

    private void OnCellChanged(Entity<ProdComponent> ent)
    {
        if (TerminatingOrDeleted(ent) || !Initialized(ent))
            return;

        _toggle.TryDeactivate(ent.Owner, predicted: false);
        UpdateVisuals(ent);
    }

    private void OnActivateAttempt(Entity<ProdComponent> ent, ref ItemToggleActivateAttemptEvent args)
    {
        if (_battery.TryGetBatteryComponent(ent, out var battery, out _) && battery.CurrentCharge >= ent.Comp.EnergyPerUse)
            return;

        args.Popup = Loc.GetString("stunbaton-component-low-charge");
        args.Cancelled = true;
    }

    private void OnToggled(Entity<ProdComponent> ent, ref ItemToggledEvent args)
    {
        _item.SetHeldPrefix(ent, args.Activated ? "on" : "off");
        UpdateVisuals(ent);
    }

    private void OnHitAttempt(Entity<ProdComponent> ent, ref StaminaDamageOnHitAttemptEvent args)
    {
        if (!_toggle.IsActivated(ent.Owner) || !_battery.TryGetBatteryComponent(ent, out var battery, out var cell))
        {
            args.Cancelled = true;
            return;
        }

        // A swing at a wall or a crate is not a stun, it must not waste the cell.
        if (!args.HitEntities.Any(HasComp<StaminaComponent>))
            return;

        if (!_battery.TryUseCharge(cell.Value, ent.Comp.EnergyPerUse, battery))
        {
            args.Cancelled = true;
            return;
        }

        if (battery.CurrentCharge < ent.Comp.EnergyPerUse)
            _toggle.TryDeactivate(ent.Owner, predicted: false);
    }

    private void OnExamined(Entity<ProdComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(_toggle.IsActivated(ent.Owner) ? "comp-stunprod-examined-on" : "comp-stunprod-examined-off"));

        if (!_battery.TryGetBatteryComponent(ent, out var battery, out _))
            return;

        var hits = (int) (battery.CurrentCharge / ent.Comp.EnergyPerUse);
        args.PushMarkup(Loc.GetString("melee-battery-examine", ("color", "yellow"), ("count", hits)));
    }

    private void OnEmp(Entity<ProdComponent> ent, ref EmpPulseEvent args)
    {
        args.Affected = true;
        _toggle.TryDeactivate(ent.Owner, predicted: false);
    }

    private void UpdateVisuals(Entity<ProdComponent> ent)
    {
        var state = ProdState.NoCell;
        if (_battery.TryGetBatteryComponent(ent, out _, out _))
            state = _toggle.IsActivated(ent.Owner) ? ProdState.On : ProdState.Off;

        _appearance.SetData(ent, ProdVisuals.State, state);
    }
}
