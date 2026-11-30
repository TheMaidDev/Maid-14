using System;
using Content.Client._Maid.Hacking;
using Content.Shared._Maid.Hacking;
using NUnit.Framework;

namespace Content.Tests.Client._Maid.Hacking;

[TestFixture]
public sealed class HackStylePaletteTest
{
    [Test]
    public void EveryStyleHasPalette()
    {
        foreach (var style in Enum.GetValues<HackStyle>())
        {
            Assert.That(HackStylePalette.TryGet(style, out var palette), Is.True, $"No palette for {style}");
            Assert.That(palette.Pipes, Is.Not.Empty, $"No pipe colours for {style}");
            Assert.That(HackStylePalette.For(style), Is.SameAs(palette));
        }
    }

    [Test]
    public void StylesDiffer()
    {
        Assert.That(HackStylePalette.Syndicate.WindowBackground,
            Is.Not.EqualTo(HackStylePalette.Nanotrasen.WindowBackground));
        Assert.That(HackStylePalette.For((HackStyle) 255), Is.SameAs(HackStylePalette.Nanotrasen));
    }

    [Test]
    public void StateCarriesStyle()
    {
        var state = new HackBuiState(0, Array.Empty<byte>(), Array.Empty<byte>(), TimeSpan.Zero, false)
        {
            Style = HackStyle.Syndicate,
        };
        Assert.That(state.Style, Is.EqualTo(HackStyle.Syndicate));
        Assert.That(new HackableComponent().Style, Is.EqualTo(HackStyle.Nanotrasen));
    }
}
