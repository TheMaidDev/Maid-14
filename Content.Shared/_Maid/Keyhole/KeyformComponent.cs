using Robust.Shared.Audio;
using Robust.Shared.Serialization;

namespace Content.Shared._Maid.Keyhole;

/// <summary>
/// Remembers the pattern of the first key pressed into it and gives that pattern to all the next ones.
/// </summary>
[RegisterComponent]
public sealed partial class KeyformComponent : Component
{
    /// <summary>
    /// The remembered pattern, null while the form is empty.
    /// </summary>
    [DataField]
    public int? FormId;

    [DataField]
    public SoundSpecifier PressSound = new SoundPathSpecifier("/Audio/_Maid/Items/Keys/form_press.ogg");
}

[Serializable, NetSerializable]
public enum KeyformVisuals : byte
{
    IsUsed,
    Layer,
}
