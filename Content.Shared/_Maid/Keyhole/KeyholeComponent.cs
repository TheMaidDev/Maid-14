using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Maid.Keyhole;

/// <summary>
/// A door that can be locked with a <see cref="KeyComponent"/>. The first key used on it becomes the only fitting one.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class KeyholeComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Locked;

    /// <summary>
    /// Pattern of the fitting key, null while no key was used on the door.
    /// </summary>
    [DataField]
    public int? FormId;

    /// <summary>
    /// False for the doors that should not have a lock, although their parent has it.
    /// </summary>
    [DataField]
    public bool CanLock = true;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(1);

    [DataField]
    public SoundSpecifier LockedSound = new SoundPathSpecifier("/Audio/_Maid/Items/Keys/door_locked.ogg", AudioParams.Default.WithVolume(-3f));

    [DataField]
    public SoundSpecifier LockSound = new SoundPathSpecifier("/Audio/_Maid/Items/Keys/door_lock.ogg", AudioParams.Default.WithVolume(-5f));

    [DataField]
    public SoundSpecifier UnlockSound = new SoundPathSpecifier("/Audio/_Maid/Items/Keys/door_unlock.ogg", AudioParams.Default.WithVolume(-5f));
}

[Serializable, NetSerializable]
public sealed partial class KeyInsertDoAfterEvent : SimpleDoAfterEvent;
