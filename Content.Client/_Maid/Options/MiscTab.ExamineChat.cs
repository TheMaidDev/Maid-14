using Content.Shared._Maid.CVars;
using Content.Shared._Maid.UserInterface;
using Robust.Shared.Timing;

namespace Content.Client.Options.UI.Tabs;

public sealed partial class MiscTab
{
    private void InitializeExamineChatCharacters()
    {
        Control.AddOptionCheckBox(MaidCVars.ExamineChatCharacters, ExamineChatCharactersCheckBox);
    }

    /// <summary>
    ///     The checkbox for characters in chat only matters with the "None" style, so it is only shown then.
    ///     Checked every frame: "Reset" and "Default" change the style without raising any event.
    /// </summary>
    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        ExamineChatCharactersCheckBox.Visible = DropDownDetailedExamineType.Button.SelectedMetadata is int style
                                                && style == (int) DetailedExamineType.None;
    }
}
