using Content.Shared._Maid.CVars;
using Content.Shared._Maid.UserInterface;
using Robust.Shared.Configuration;

namespace Content.Client.Options.UI.Tabs;

public sealed partial class MiscTab
{
    /// <summary>
    ///     The checkbox for characters and injuries in chat only matters with the "None" style, so it is only shown then.
    /// </summary>
    private void InitializeExamineChatCharacters(OptionDropDownCVar<int> style)
    {
        Control.AddOptionCheckBox(MaidCVars.ExamineChatCharacters, ExamineChatCharactersCheckBox);

        var cfg = IoCManager.Resolve<IConfigurationManager>();
        ExamineChatCharactersCheckBox.Visible = cfg.GetCVar(MaidCVars.DetailedExamineStyle) == (int) DetailedExamineType.None;
        style.ImmediateValueChanged += value => ExamineChatCharactersCheckBox.Visible = value == (int) DetailedExamineType.None;
    }
}
