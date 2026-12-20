using System.Linq;
using Robust.Shared.Random;

namespace Content.Server.Chat.Systems;

/// <summary>
///     Typed emotes that the game recognises by an English chat trigger ("does a flip!", "spins")
///     are shown with the emote's localized chat message instead of the raw English text.
///     Free-form emote text and text with Cyrillic letters are left as typed.
/// </summary>
public sealed partial class ChatSystem
{
    private string LocalizeTypedEmote(EntityUid source, string action)
    {
        if (string.IsNullOrWhiteSpace(action) || action.Any(IsCyrillic))
            return action;

        // Same normalisation as TryEmoteChatInput: lower case, leading/trailing punctuation removed.
        var key = action.Trim().ToLower().Trim();
        var start = 0;
        var end = key.Length;
        while (end > 0 && char.IsPunctuation(key[end - 1]))
            end--;
        while (start < end && char.IsPunctuation(key[start]))
            start++;
        key = key[start..end];
        if (!_wordEmoteDict.TryGetValue(key, out var emote) ||
            emote.ChatMessages.Count == 0 ||
            !AllowedToUseEmote(source, emote))
        {
            return action;
        }

        return Loc.GetString(_random.Pick(emote.ChatMessages), ("entity", source));
    }

    private static bool IsCyrillic(char c)
    {
        return c is >= '\u0400' and <= '\u04FF';
    }
}
