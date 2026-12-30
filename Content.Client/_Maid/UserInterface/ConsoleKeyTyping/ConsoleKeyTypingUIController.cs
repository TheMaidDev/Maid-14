using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Input;

namespace Content.Client._Maid.UserInterface.ConsoleKeyTyping;

/// <summary>
/// On some keyboard layouts the debug console key is also a letter (Ё on the Russian one).
/// While the player is typing on such a layout, the key only types its letter and does not toggle the console.
/// </summary>
public sealed partial class ConsoleKeyTypingUIController : UIController
{
    [Dependency] private readonly IInputManager _input = default!;

    public override void Initialize()
    {
        base.Initialize();

        _input.FirstChanceOnKeyEvent += OnKeyEvent;
    }

    private void OnKeyEvent(KeyEventArgs args, KeyEventType type)
    {
        if (type == KeyEventType.Up || args.Handled || args.Control || args.Alt || args.System)
            return;

        if (!IsConsoleKey(args.Key) || !ShouldTypeLetter(_input.GetKeyName(args.Key), UIManager.KeyboardFocused))
            return;

        // Only blocks the key binds, the letter itself arrives as a separate text event.
        args.Handle();
    }

    private bool IsConsoleKey(Keyboard.Key key)
    {
        foreach (var bind in _input.GetKeyBindings(EngineKeyFunctions.ShowDebugConsole))
        {
            if (bind.BaseKey == key && bind.Mod1 == Keyboard.Key.Unknown)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether the console key should type its letter instead of toggling the console.
    /// </summary>
    /// <param name="keyName">Name of the key on the current keyboard layout.</param>
    /// <param name="focused">The control that has the keyboard focus.</param>
    public static bool ShouldTypeLetter(string keyName, Control? focused)
    {
        if (keyName.Length != 1 || !char.IsLetter(keyName[0]))
            return false;

        return focused switch
        {
            // The key still closes the console while nothing is typed into it.
            LineEdit { Editable: true } line => line.Text.Length != 0 || !IsInConsole(line),
            TextEdit { Editable: true } => true,
            _ => false,
        };
    }

    private static bool IsInConsole(Control control)
    {
        for (var parent = control.Parent; parent != null; parent = parent.Parent)
        {
            if (parent is DebugConsole)
                return true;
        }

        return false;
    }
}
