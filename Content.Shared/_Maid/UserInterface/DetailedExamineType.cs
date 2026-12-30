using Robust.Shared.Serialization;

namespace Content.Shared._Maid.UserInterface;

[Serializable, NetSerializable]
public enum DetailedExamineType
{
    None,
    Legacy,
    Fancy,

    /// <summary>
    ///     Only characters are written to chat: the name, the card and the clothes, without the frame and icons.
    /// </summary>
    Partial,
}
