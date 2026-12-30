// SPDX-FileCopyrightText: 2026 Muzy <190430566+Muzy886@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Client._Maid.Stylesheets;
using Content.Shared.Access;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client.Access.UI;

/// <summary>
/// The ID card console shows accesses in department columns, colored like their department.
/// </summary>
public sealed partial class AccessLevelControl
{
    /// <summary>
    /// Accesses in the order they are listed, with the color of their department. Every department is a column.
    /// </summary>
    private static readonly Dictionary<ProtoId<AccessLevelPrototype>, string> DepartmentStyles = new()
    {
        ["Captain"] = DepartmentButtonStyles.Command,
        ["HeadOfPersonnel"] = DepartmentButtonStyles.Command,
        ["HeadOfSecurity"] = DepartmentButtonStyles.Command,
        ["ChiefMedicalOfficer"] = DepartmentButtonStyles.Command,
        ["ChiefEngineer"] = DepartmentButtonStyles.Command,
        ["ResearchDirector"] = DepartmentButtonStyles.Command,
        ["Quartermaster"] = DepartmentButtonStyles.Command,
        ["Command"] = DepartmentButtonStyles.Command,
        ["Armory"] = DepartmentButtonStyles.Security,
        ["Brig"] = DepartmentButtonStyles.Security,
        ["Security"] = DepartmentButtonStyles.Security,
        ["Detective"] = DepartmentButtonStyles.Security,
        ["Lawyer"] = DepartmentButtonStyles.Security,
        ["Chemistry"] = DepartmentButtonStyles.Medical,
        ["Cryogenics"] = DepartmentButtonStyles.Medical,
        ["Medical"] = DepartmentButtonStyles.Medical,
        ["Atmospherics"] = DepartmentButtonStyles.Engineering,
        ["Engineering"] = DepartmentButtonStyles.Engineering,
        ["External"] = DepartmentButtonStyles.Engineering,
        ["Maintenance"] = DepartmentButtonStyles.Engineering,
        ["Research"] = DepartmentButtonStyles.Science,
        ["Robotics"] = DepartmentButtonStyles.Science,
        ["Cargo"] = DepartmentButtonStyles.Cargo,
        ["Salvage"] = DepartmentButtonStyles.Cargo,
        ["Service"] = DepartmentButtonStyles.Civilian,
        ["Theatre"] = DepartmentButtonStyles.Civilian,
        ["Bar"] = DepartmentButtonStyles.Civilian,
        ["Chapel"] = DepartmentButtonStyles.Civilian,
        ["Hydroponics"] = DepartmentButtonStyles.Civilian,
        ["Janitor"] = DepartmentButtonStyles.Civilian,
        ["Kitchen"] = DepartmentButtonStyles.Civilian,
    };

    public void PopulateWithDepartmentColors(
        List<ProtoId<AccessLevelPrototype>> accessLevels,
        IPrototypeManager prototypeManager)
    {
        var sorted = DepartmentStyles.Keys.Where(accessLevels.Contains)
            .Concat(accessLevels.Where(access => !DepartmentStyles.ContainsKey(access)))
            .ToList();

        Populate(sorted, prototypeManager);

        foreach (var department in ButtonsList.GroupBy(b => DepartmentStyles.GetValueOrDefault(b.Key, DepartmentButtonStyles.Specific)))
        {
            var column = new GridContainer();

            foreach (var (_, button) in department)
            {
                button.AddStyleClass(department.Key);
                button.Orphan();
                column.AddChild(button);
            }

            AddChild(column);
        }

        // The console may have no access levels at all, and a grid needs at least one column.
        Columns = Math.Max(1, ChildCount);
    }

    public void Filter(string query)
    {
        foreach (var (access, button) in ButtonsList)
        {
            button.Visible = access.Id.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                             || button.Text?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true;
        }

        foreach (var column in Children)
        {
            column.Visible = column.Children.Any(button => button.Visible);
        }
    }
}
