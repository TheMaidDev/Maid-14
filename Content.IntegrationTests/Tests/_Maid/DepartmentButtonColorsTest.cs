using System.Collections.Generic;
using System.Linq;
using Content.Client._Maid.Stylesheets;
using Content.Client.Access.UI;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Systems.Ghost.Controls;
using Content.Shared.Access.Components;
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
    // In the order of the old build.
    private static readonly (string Department, string Style)[] DepartmentStyles =
    [
        ("CentralCommand", DepartmentButtonStyles.Command),
        ("Command", DepartmentButtonStyles.Command),
        ("Security", DepartmentButtonStyles.Security),
        ("Lawyer", DepartmentButtonStyles.Justice),
        ("Medical", DepartmentButtonStyles.Medical),
        ("Engineering", DepartmentButtonStyles.Engineering),
        ("Science", DepartmentButtonStyles.Science),
        ("Silicon", DepartmentButtonStyles.Silicon),
        ("Cargo", DepartmentButtonStyles.Cargo),
        ("Civilian", DepartmentButtonStyles.Civilian),
        ("Specific", DepartmentButtonStyles.Specific),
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
            var buttons = GetButtons(window).Where(b => b.Text == "Wizard" || protoMan.HasIndex<DepartmentPrototype>(b.Text!)).ToList();
            var expected = DepartmentStyles.Prepend(("Wizard", DepartmentButtonStyles.Antagonist)).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(buttons.Select(b => b.Text), Is.EqualTo(expected.Select(e => e.Item1)));

                foreach (var (button, (department, style)) in buttons.Zip(expected))
                {
                    Assert.That(button.ActualModulateSelf, Is.EqualTo(DepartmentButtonStyles.Colors[style]), department);
                }
            });

            window.Close();
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task IdConsoleIsColored()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var ui = client.ResolveDependency<IUserInterfaceManager>();
        var protoMan = client.ResolveDependency<IPrototypeManager>();
        var accesses = new IdCardConsoleComponent().AccessLevels;
        AccessLevelControl control = default!;

        await client.WaitPost(() =>
        {
            control = new AccessLevelControl();
            control.PopulateWithDepartmentColors(accesses, protoMan);
            ui.StateRoot.AddChild(control);
        });

        await client.WaitRunTicks(5);

        await client.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(control.ButtonsList.Keys, Is.EquivalentTo(accesses));

                // Command, security, medical, engineering, science, cargo and service.
                Assert.That(control.Columns, Is.EqualTo(7));
                Assert.That(control.Children.Select(column => column.ChildCount), Is.EqualTo(new[] { 8, 5, 3, 4, 2, 2, 7 }));
                // The columns fit into the default game window.
                Assert.That(control.DesiredSize.X, Is.InRange(300, 1250));

                control.Filter(control.ButtonsList["Brig"].Text!);
                Assert.That(control.ButtonsList.Where(b => b.Value.Visible).Select(b => b.Key.Id), Is.EqualTo(new[] { "Brig" }));
                Assert.That(control.Children.Count(column => column.Visible), Is.EqualTo(1));

                control.Filter(string.Empty);
                Assert.That(control.ButtonsList.Values.All(b => b.Visible) && control.Children.All(column => column.Visible));

                foreach (var (access, button) in control.ButtonsList)
                {
                    Assert.That(IsColored(button.ActualModulateSelf), $"{access} is gray");
                }

                foreach (var (access, style) in new[]
                         {
                             ("Captain", DepartmentButtonStyles.Command),
                             ("Quartermaster", DepartmentButtonStyles.Command),
                             ("Security", DepartmentButtonStyles.Security),
                             ("Chemistry", DepartmentButtonStyles.Medical),
                             ("Atmospherics", DepartmentButtonStyles.Engineering),
                             ("Research", DepartmentButtonStyles.Science),
                             ("Cargo", DepartmentButtonStyles.Cargo),
                             ("Kitchen", DepartmentButtonStyles.Civilian),
                         })
                {
                    Assert.That(control.ButtonsList[access].ActualModulateSelf, Is.EqualTo(DepartmentButtonStyles.Colors[style]), access);
                }
            });

            control.Orphan();
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// The console blocks its buttons without a card and presses those the card has: they must not turn gray.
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

                    if (style != DepartmentButtonStyles.Specific)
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
