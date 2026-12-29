using Content.Client.Stylesheets;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Robust.Client.UserInterface.StylesheetHelpers;

namespace Content.Client._Maid.Stylesheets;

/// <summary>
/// Buttons in the colors of the departments: the ghost teleport menu and the ID card console.
/// </summary>
public static class DepartmentButtonStyles
{
    public const string Command = "ButtonColorCommandDepartment";
    public const string Security = "ButtonColorSecurityDepartment";
    public const string Justice = "ButtonColorJusticeDepartment";
    public const string Medical = "ButtonColorMedicalDepartment";
    public const string Engineering = "ButtonColorEngineeringDepartment";
    public const string Science = "ButtonColorScienceDepartment";
    public const string Silicon = "ButtonColorSiliconDepartment";
    public const string Cargo = "ButtonColorCargoDepartment";
    public const string Civilian = "ButtonColorCivilianDepartment";
    public const string Specific = "ButtonColorSpecificDepartment";
    public const string Antagonist = "ButtonColorAntagonistDepartment";

    public static readonly Dictionary<string, Color> Colors = new()
    {
        [Command] = Color.FromHex("#436BAD"),
        [Security] = Color.FromHex("#BF5454"),
        [Justice] = Color.FromHex("#8E3D3D"),
        [Medical] = Color.FromHex("#4494C8"),
        [Engineering] = Color.FromHex("#FDA55E"),
        [Science] = Color.FromHex("#984EB4"),
        [Silicon] = Color.FromHex("#2FB5A5"),
        [Cargo] = Color.FromHex("#9E6A34"),
        [Civilian] = Color.FromHex("#40A166"),
        [Specific] = Color.FromHex("#969696"),
        [Antagonist] = Color.FromHex("#7F4141"),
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
