using Content.Server.Construction;
using Content.Shared.Construction;
using Content.Shared._Maid.Keyhole;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Tools.Components;
using Robust.Shared.Random;

namespace Content.Server._Maid.Keyhole;

public sealed class KeyholeSystem : SharedKeyholeSystem
{
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<KeyComponent, MapInitEvent>(OnKeyMapInit);
        SubscribeLocalEvent<KeyComponent, AfterInteractEvent>(OnKeyUsed);
        SubscribeLocalEvent<KeyholeComponent, KeyInsertDoAfterEvent>(OnKeyTurned);
        SubscribeLocalEvent<KeyholeComponent, InteractUsingEvent>(OnInteractUsing, before: [typeof(ConstructionSystem)]);
        SubscribeLocalEvent<KeyholeComponent, ConstructionInteractDoAfterEvent>(OnConstructionDoAfter, before: [typeof(ConstructionSystem)]);
    }

    private void OnKeyMapInit(Entity<KeyComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.FormId ??= _random.Next();
    }

    private void OnKeyUsed(Entity<KeyComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (TryComp<KeyformComponent>(target, out var keyform))
        {
            args.Handled = true;
            PressIntoForm(ent, (target, keyform), args.User);
            return;
        }

        if (!TryComp<KeyholeComponent>(target, out var keyhole) || !keyhole.CanLock || !IsClosed(target))
            return;

        args.Handled = true;

        if (!Fits(ent, keyhole))
        {
            Popup.PopupEntity(Loc.GetString("door-keyhole-different-form"), target, args.User);
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, keyhole.Delay, new KeyInsertDoAfterEvent(), target, target, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });
    }

    private void OnKeyTurned(Entity<KeyholeComponent> ent, ref KeyInsertDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || !IsClosed(ent) || !TryComp<KeyComponent>(args.Used, out var key) || !Fits(key, ent))
            return;

        args.Handled = true;

        ent.Comp.FormId = key.FormId;
        ent.Comp.Locked = !ent.Comp.Locked;
        Dirty(ent);

        Audio.PlayPvs(ent.Comp.Locked ? ent.Comp.LockSound : ent.Comp.UnlockSound, ent);
        Popup.PopupEntity(Loc.GetString(ent.Comp.Locked ? "key-lock-message" : "key-unlock-message", ("name", Identity.Entity(args.User, EntityManager))), ent);
    }

    /// <summary>
    /// A locked door cannot be taken apart with tools.
    /// </summary>
    private void OnInteractUsing(Entity<KeyholeComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !ent.Comp.Locked || !HasComp<ToolComponent>(args.Used))
            return;

        args.Handled = true;
        Popup.PopupEntity(Loc.GetString("construction-examine-condition-door-locked"), ent, args.User);
    }

    /// <summary>
    /// Taking the door apart could start before it was locked: the lock is checked again when the work is done.
    /// </summary>
    private void OnConstructionDoAfter(Entity<KeyholeComponent> ent, ref ConstructionInteractDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || !ent.Comp.Locked)
            return;

        args.Handled = true;
        Popup.PopupEntity(Loc.GetString("construction-examine-condition-door-locked"), ent, args.User);
    }

    private void PressIntoForm(Entity<KeyComponent> key, Entity<KeyformComponent> form, EntityUid user)
    {
        var message = "key-pressed-in-keyform-message";
        if (form.Comp.FormId == null)
        {
            message = "key-pressed-in-keyform-message-first";
            form.Comp.FormId = key.Comp.FormId;
            _appearance.SetData(form, KeyformVisuals.IsUsed, true);
        }
        else
        {
            key.Comp.FormId = form.Comp.FormId;
        }

        Audio.PlayPvs(form.Comp.PressSound, form);
        Popup.PopupEntity(Loc.GetString(message, ("user", Identity.Entity(user, EntityManager)), ("key", key)), form);
    }

    private static bool Fits(KeyComponent key, KeyholeComponent keyhole)
    {
        return keyhole.FormId == null || keyhole.FormId == key.FormId;
    }
}
