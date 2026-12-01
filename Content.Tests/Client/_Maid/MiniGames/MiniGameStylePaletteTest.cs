using System;
using Content.Client._Maid.MiniGames;
using Content.Shared._Maid.MiniGames;
using NUnit.Framework;

namespace Content.Tests.Client._Maid.MiniGames;

[TestFixture]
public sealed class MiniGameStylePaletteTest
{
    [Test]
    public void EveryStyleHasPalette()
    {
        foreach (var style in Enum.GetValues<MiniGameStyle>())
        {
            Assert.That(MiniGameStylePalette.TryGet(style, out var palette), Is.True, $"No palette for {style}");
            Assert.That(palette.Pipes, Is.Not.Empty, $"No pipe colours for {style}");
            Assert.That(MiniGameStylePalette.For(style), Is.SameAs(palette));
        }
    }

    [Test]
    public void StylesDiffer()
    {
        Assert.That(MiniGameStylePalette.Syndicate.WindowBackground,
            Is.Not.EqualTo(MiniGameStylePalette.Nanotrasen.WindowBackground));
        Assert.That(MiniGameStylePalette.For((MiniGameStyle) 255), Is.SameAs(MiniGameStylePalette.Nanotrasen));
    }

    [Test]
    public void StateCarriesStyle()
    {
        var state = new MiniGameBuiState(0, Array.Empty<byte>(), Array.Empty<byte>(), TimeSpan.Zero, false)
        {
            Style = MiniGameStyle.Syndicate,
        };
        Assert.That(state.Style, Is.EqualTo(MiniGameStyle.Syndicate));
        Assert.That(new MiniGameComponent().Style, Is.EqualTo(MiniGameStyle.Nanotrasen));
    }
}
