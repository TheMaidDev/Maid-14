using Content.Client.Stylesheets;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Robust.Client.UserInterface.StylesheetHelpers;

namespace Content.Client._Maid.Stylesheets;

/// <summary>
/// Department colors of the ghost teleport menu buttons in every button state.
/// </summary>
/// <remarks>
/// StyleNano colors these buttons only in their normal state, so a hovered or pressed button turned gray.
/// </remarks>
public static class DepartmentButtonStyles
{
    public const string Justice = "ButtonColorJusticeDepartment";

    public static readonly Dictionary<string, Color> Colors = new()
    {
        ["ButtonColorCommandDepartment"] = StyleNano.ButtonColorCommandDepartment,
        ["ButtonColorSecurityDepartment"] = StyleNano.ButtonColorSecurityDepartment,
        [Justice] = Color.FromHex("#8E3D3D"),
        ["ButtonColorMedicalDepartment"] = StyleNano.ButtonColorMedicalDepartment,
        ["ButtonColorEngineeringDepartment"] = StyleNano.ButtonColorEngineeringDepartment,
        ["ButtonColorScienceDepartment"] = StyleNano.ButtonColorScienceDepartment,
        ["ButtonColorCargoDepartment"] = StyleNano.ButtonColorCargoDepartment,
        ["ButtonColorCivilianDepartment"] = StyleNano.ButtonColorCivilianDepartment,
        ["ButtonColorSpecificDepartment"] = StyleNano.ButtonColorSpecificDepartment,
        ["ButtonColorAntagonistDepartment"] = StyleNano.ButtonColorAntagonistDepartment,
    };

    /// <summary>
    /// Every state needs its own rule, otherwise the general gray color of that state wins.
    /// </summary>
    public static IEnumerable<StyleRule> GetRules()
    {
        foreach (var (styleClass, color) in Colors)
        {
            yield return GetRule(styleClass, ContainerButton.StylePseudoClassNormal, color);
            yield return GetRule(styleClass, ContainerButton.StylePseudoClassHover, Color.InterpolateBetween(color, Color.White, 0.2f));
            yield return GetRule(styleClass, ContainerButton.StylePseudoClassPressed, Color.InterpolateBetween(color, Color.Black, 0.65f));
            yield return GetRule(styleClass, ContainerButton.StylePseudoClassDisabled, Color.InterpolateBetween(color, StyleNano.ButtonColorDisabled, 0.55f));
        }
    }

    private static StyleRule GetRule(string styleClass, string state, Color color)
    {
        return Element<Button>().Class(styleClass).Pseudo(state).Prop(Control.StylePropertyModulateSelf, color);
    }
}
