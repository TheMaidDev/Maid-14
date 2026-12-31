using Content.Shared.Doors;
using Content.Shared.Doors.Components;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Prying.Components;
using Robust.Shared.Audio.Systems;

namespace Content.Shared._Maid.Keyhole;

public abstract class SharedKeyholeSystem : EntitySystem
{
    [Dependency] protected readonly SharedAudioSystem Audio = default!;
    [Dependency] protected readonly SharedPopupSystem Popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<KeyholeComponent, BeforeDoorOpenedEvent>(OnBeforeOpened);
        SubscribeLocalEvent<KeyholeComponent, BeforePryEvent>(OnBeforePry);
        SubscribeLocalEvent<KeyholeComponent, ActivateInWorldEvent>(OnActivate);
    }

    private void OnBeforeOpened(Entity<KeyholeComponent> ent, ref BeforeDoorOpenedEvent args)
    {
        if (ent.Comp.Locked)
            args.Cancel();
    }

    private void OnBeforePry(Entity<KeyholeComponent> ent, ref BeforePryEvent args)
    {
        if (!ent.Comp.Locked)
            return;

        args.Cancelled = true;
        args.Message = "door-locked-via-key";
    }

    /// <summary>
    /// Only tells the user why the door does not open, <see cref="OnBeforeOpened"/> is what keeps it closed.
    /// </summary>
    private void OnActivate(Entity<KeyholeComponent> ent, ref ActivateInWorldEvent args)
    {
        if (!ent.Comp.Locked || !args.Complex || !IsClosed(ent))
            return;

        Audio.PlayPredicted(ent.Comp.LockedSound, ent, args.User);
        Popup.PopupClient(Loc.GetString("door-locked-via-key"), ent, args.User);
    }

    protected bool IsClosed(EntityUid door)
    {
        return CompOrNull<DoorComponent>(door)?.State == DoorState.Closed;
    }
}
