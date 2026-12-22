using Content.Server.Administration.Logs;
using Content.Server.DoAfter;
using Content.Server.Electrocution;
using Content.Server.Medical;
using Content.Server.PowerCell;
using Content.Shared._Maid.Medical;
using Content.Shared.ActionBlocker;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Emag.Systems;
using Content.Shared.Interaction;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Medical;
using Content.Shared.Mobs.Systems;
using Content.Shared.Timing;
using Robust.Shared.Audio.Systems;

namespace Content.Server._Maid.Medical;

/// <summary>
/// Lets emagged defibrillators shock living targets. Critical and dead ones are left to <see cref="DefibrillatorSystem"/>.
/// </summary>
public sealed class EmaggableDefibrillatorSystem : EntitySystem
{
    [Dependency] private readonly ActionBlockerSystem _blocker = default!;
    [Dependency] private readonly DefibrillatorSystem _defibrillator = default!;
    [Dependency] private readonly DoAfterSystem _doAfter = default!;
    [Dependency] private readonly ElectrocutionSystem _electrocution = default!;
    [Dependency] private readonly EmagSystem _emag = default!;
    [Dependency] private readonly IAdminLogManager _adminLog = default!;
    [Dependency] private readonly ItemToggleSystem _toggle = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly PowerCellSystem _powerCell = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly UseDelaySystem _useDelay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EmaggableDefibrillatorComponent, GotEmaggedEvent>(OnEmagged);
        SubscribeLocalEvent<EmaggableDefibrillatorComponent, AfterInteractEvent>(OnAfterInteract, after: [typeof(DefibrillatorSystem)]);
        SubscribeLocalEvent<EmaggableDefibrillatorComponent, EmaggedDefibrillatorZapDoAfterEvent>(OnDoAfter);
    }

    private void OnEmagged(Entity<EmaggableDefibrillatorComponent> ent, ref GotEmaggedEvent args)
    {
        if (_emag.CompareFlag(args.Type, EmagType.Interaction) && !_emag.CheckFlag(ent, EmagType.Interaction))
            args.Handled = true;
    }

    private void OnAfterInteract(Entity<EmaggableDefibrillatorComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!TryComp<DefibrillatorComponent>(ent, out var defib) || !CanShock((ent, defib), args.User, target))
            return;

        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, defib.DoAfterDuration,
            new EmaggedDefibrillatorZapDoAfterEvent(), ent, target, ent)
        {
            NeedHand = true,
            BreakOnMove = !defib.AllowDoAfterMovement,
            MultiplyDelay = false,
        });

        if (args.Handled)
            _audio.PlayPvs(defib.ChargeSound, ent);
    }

    private void OnDoAfter(Entity<EmaggableDefibrillatorComponent> ent, ref EmaggedDefibrillatorZapDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target)
            return;

        if (!TryComp<DefibrillatorComponent>(ent, out var defib) ||
            !CanShock((ent, defib), args.User, target) ||
            !_powerCell.TryUseActivatableCharge(ent, user: args.User))
            return;

        args.Handled = true;

        _audio.PlayPvs(defib.ZapSound, ent);
        _electrocution.TryDoElectrocution(target, ent, ent.Comp.Damage, defib.WritheDuration, true, ignoreInsulation: true);
        _adminLog.Add(LogType.Electrocution, LogImpact.High,
            $"{ToPrettyString(args.User):user} shocked {ToPrettyString(target):target} with an emagged {ToPrettyString(ent):tool}");

        _useDelay.SetLength(ent.Owner, defib.ZapDelay, defib.DelayId);
        _useDelay.TryResetDelay(ent, id: defib.DelayId);

        if (!_powerCell.HasActivatableCharge(ent))
            _toggle.TryDeactivate(ent.Owner);
    }

    private bool CanShock(Entity<DefibrillatorComponent> defib, EntityUid user, EntityUid target)
    {
        return _emag.CheckFlag(defib, EmagType.Interaction)
               && _mobState.IsAlive(target)
               && _blocker.CanAttack(user, target)
               && _defibrillator.CanZap(defib, target, component: defib.Comp, targetCanBeAlive: true);
    }
}
