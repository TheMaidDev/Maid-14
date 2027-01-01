using Robust.Shared.Utility;

namespace Content.Server._Maid.Examine;

/// <summary>
///     Raised on a character whose player has clicked the body figure on the screen: the answer is shown only in chat,
///     unlike the health button, which has its own window at the cursor.
/// </summary>
public sealed class BodyFigureExaminedEvent(FormattedMessage message) : EntityEventArgs
{
    public readonly FormattedMessage Message = message;
}
