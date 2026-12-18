using System.Numerics;
using Content.Client.Administration.UI.BanPanel;
using Content.Client.Administration.UI.Logs;
using Content.Client.Atmos.Monitor.UI;
using Content.Client.Chemistry.UI;
using Content.Client.Construction.UI;
using Content.Client.Info.PlaytimeStats;
using Content.Client.Kitchen.UI;
using Content.Client.Lathe.UI;
using Content.Client.Mech.Ui;
using Content.Client.PDA;
using Content.Client.Research.UI;
using Content.Client.Silicons.Borgs;
using Content.Client.UserInterface.Systems.Atmos.GasTank;
using Content.IntegrationTests.Tests.Interaction;
using Robust.Client.UserInterface.CustomControls;

namespace Content.IntegrationTests.Tests._Maid;

[TestFixture]
public sealed class ArchivedWindowTest : InteractionTest
{
    [Test]
    public async Task WindowsOpenAndMeasure()
    {
        await Client.WaitAssertion(() =>
        {
            Check(new AdminLogsWindow());
            Check(new BanPanel());
            Check(new AirAlarmWindow());
            Check(new ReagentDispenserWindow());
            Check(new ChemMasterWindow());
            Check(new ConstructionMenu());
            Check(new PlaytimeStatsWindow());
            Check(new MicrowaveMenu());
            Check(new LatheMenu());
            Check(new MechMenu());
            Check(new PdaMenu());
            Check(new DiskConsoleMenu());
            Check(new BorgMenu());
            Check(new GasTankWindow());
            Check(new TileSpawnWindow());
        });
    }

    private static void Check(BaseWindow window)
    {
        try
        {
            window.OpenCentered();
            window.Measure(new Vector2(960, 720));
            Assert.That(window.IsOpen, Is.True, window.GetType().Name);
            Assert.That(window.DesiredSize.X, Is.InRange(1f, 960f), window.GetType().Name);
            Assert.That(window.DesiredSize.Y, Is.InRange(1f, 720f), window.GetType().Name);
        }
        finally
        {
            window.Close();
        }
    }
}
