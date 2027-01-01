using System.Collections.Generic;
using System.Linq;
using Content.Client._Maid.Stylesheets;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Systems.Ghost.Controls;
using Content.Shared.Ghost;
using Content.Shared.Roles;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class DepartmentButtonColorsTest
{
    // As in WD (July 2024); CentralCommand and Silicon were not separate there.
    private static readonly string[] DepartmentOrder =
    [
        "CentralCommand", "Command", "Security", "Lawyer", "Medical", "Engineering", "Science", "Silicon", "Cargo",
        "Civilian", "Specific",
    ];

    /// <summary>
    /// Without a job the mind of the Inspector ghost role has no department, and the ghost menu shows it as unknown.
    /// </summary>
    [Test]
    public async Task InspectorGhostRoleHasJob()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;

        await server.WaitAssertion(() =>
        {
            var settings = server.ProtoMan.Index<Content.Shared.Humanoid.Prototypes.RandomHumanoidSettingsPrototype>("InspectorGear");
            Assert.That(settings.Components, Is.Not.Null);
            Assert.That(settings.Components!.TryGetValue("GhostRole", out var entry));
            var ghostRole = (Content.Server.Ghost.Roles.Components.GhostRoleComponent) entry!.Component;
            Assert.That(ghostRole.JobProto?.Id, Is.EqualTo("Inspector"));
            Assert.That(server.ProtoMan.Index<DepartmentPrototype>("CentralCommand").Roles, Does.Contain(new ProtoId<JobPrototype>("Inspector")));
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Every department button of the ghost menu has the color of its department, the lawyer has the justice color,
    /// the departments go in the WD order.
    /// </summary>
    [Test]
    public async Task GhostMenuIsColored()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var protoMan = client.ResolveDependency<IPrototypeManager>();
        GhostTargetWindow window = default!;

        await client.WaitPost(() =>
        {
            var players = protoMan.EnumeratePrototypes<DepartmentPrototype>()
                .Select(d => new GhostWarpPlayer(NetEntity.Invalid, d.ID, string.Empty, d.ID, false, false, false, true))
                .ToList();

            window = new GhostTargetWindow();
            window.UpdateWarps(players, [], [new GhostWarpGlobalAntagonist(NetEntity.Invalid, "Wizard", "Wizard", string.Empty, 0)]);
            window.Populate();
            window.OpenCentered();
        });

        await client.WaitRunTicks(5);

        await client.WaitAssertion(() =>
        {
            var buttons = GetButtons(window).ToList();
            var departments = protoMan.EnumeratePrototypes<DepartmentPrototype>().ToList();

            var order = buttons.Select(b => b.Text).Where(t => t == "Wizard" || protoMan.HasIndex<DepartmentPrototype>(t!)).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(order, Is.EqualTo(DepartmentOrder.Prepend("Wizard")));
                Assert.That(protoMan.Index<DepartmentPrototype>("Lawyer").ButtonStyle, Is.EqualTo(DepartmentButtonStyles.Justice));
                Assert.That(protoMan.Index<DepartmentPrototype>("CentralCommand").ButtonStyle, Is.EqualTo("ButtonColorCommandDepartment"));

                foreach (var department in departments)
                {
                    var button = buttons.SingleOrDefault(b => b.Text == department.ID);
                    Assert.That(button, Is.Not.Null, department.ID);
                    Assert.That(DepartmentButtonStyles.Colors, Does.ContainKey(department.ButtonStyle), department.ID);
                    Assert.That(button!.ActualModulateSelf, Is.EqualTo(DepartmentButtonStyles.Colors[department.ButtonStyle]), department.ID);
                }

                var wizard = buttons.Single(b => b.Text == "Wizard");
                Assert.That(wizard.ActualModulateSelf, Is.EqualTo(DepartmentButtonStyles.Colors["ButtonColorAntagonistDepartment"]));
            });

            window.Close();
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// A pressed or blocked department button keeps its color instead of turning gray.
    /// </summary>
    [Test]
    public async Task ColorStaysInEveryState()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var ui = client.ResolveDependency<IUserInterfaceManager>();
        var root = default(BoxContainer)!;
        var buttons = new List<(string Style, Button Normal, Button Pressed, Button Disabled)>();

        await client.WaitPost(() =>
        {
            root = new BoxContainer();
            ui.StateRoot.AddChild(root);

            foreach (var style in DepartmentButtonStyles.Colors.Keys)
            {
                var states = (style, new Button(), new Button { ToggleMode = true, Pressed = true }, new Button { Disabled = true });
                buttons.Add(states);

                foreach (var button in new[] { states.Item2, states.Item3, states.Item4 })
                {
                    button.AddStyleClass(style);
                    root.AddChild(button);
                }
            }
        });

        await client.WaitRunTicks(5);

        await client.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var (style, normal, pressed, disabled) in buttons)
                {
                    var colors = new[] { normal.ActualModulateSelf, pressed.ActualModulateSelf, disabled.ActualModulateSelf };

                    Assert.That(colors, Is.Unique, style);
                    Assert.That(pressed.ActualModulateSelf, Is.Not.EqualTo(StyleNano.ButtonColorPressed), style);
                    Assert.That(disabled.ActualModulateSelf, Is.Not.EqualTo(StyleNano.ButtonColorDisabled), style);

                    if (style != "ButtonColorSpecificDepartment")
                        Assert.That(colors.All(IsColored), $"{style} is gray in one of its states");
                }
            });

            root.Orphan();
        });

        await pair.CleanReturnAsync();
    }

    private static bool IsColored(Color color)
    {
        var max = Math.Max(color.R, Math.Max(color.G, color.B));
        var min = Math.Min(color.R, Math.Min(color.G, color.B));
        return max - min > 0.05f;
    }

    private static IEnumerable<Button> GetButtons(Control control)
    {
        foreach (var child in control.Children)
        {
            if (child is Button button)
                yield return button;

            foreach (var nested in GetButtons(child))
                yield return nested;
        }
    }
}
