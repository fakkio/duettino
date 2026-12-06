using System.Drawing;
using Duettino.Engine;

using static Duettino.Tests.HiddenMainForm;

namespace Duettino.Tests;

/// <summary>Each Source's meter in the colour the README and the site give it (site/src/styles/duettino.css).</summary>
public sealed class SourceColoursTests
{
    [Fact]
    public void The_Input_is_orange_and_the_Output_teal_as_on_the_site()
    {
        Assert.Equal(ColorTranslator.FromHtml("#d35400").ToArgb(), SourceColours.For(Source.Input).ToArgb());
        Assert.Equal(ColorTranslator.FromHtml("#138d75").ToArgb(), SourceColours.For(Source.Output).ToArgb());
    }

    [Fact]
    public void The_window_shows_the_Input_meter_in_orange_above_the_Output_meter_in_teal() => HiddenMainForm.Run(form =>
    {
        var meters = Descendants(form).OfType<LevelMeter>().OrderBy(m => form.PointToClient(m.Parent!.PointToScreen(m.Location)).Y).ToList();

        Assert.Equal(
            [SourceColours.For(Source.Input).ToArgb(), SourceColours.For(Source.Output).ToArgb()],
            meters.Select(m => m.BarColour.ToArgb()));
    });

    [Theory]
    [InlineData(Source.Input)]
    [InlineData(Source.Output)]
    public void Each_bar_keeps_3_to_1_contrast_against_the_track_and_the_window(Source source)
    {
        var bar = SourceColours.For(source);

        AssertContrast(3, bar, SystemColors.ControlLight); // the track
        AssertContrast(3, bar, SystemColors.Control); // the window
    }

    [Theory]
    [InlineData(Source.Input)]
    [InlineData(Source.Output)]
    public void Hot_is_far_darker_than_either_Source_so_it_reads_apart_without_hue(Source source)
    {
        AssertContrast(2, LevelMeter.HotColour, SourceColours.For(source));
        AssertContrast(3, LevelMeter.HotColour, SystemColors.ControlLight);
    }

    static void AssertContrast(double atLeast, Color a, Color b)
    {
        var contrast = Contrast(a, b);
        Assert.True(contrast >= atLeast, $"{a} against {b}: {contrast:0.00}:1, below {atLeast}:1");
    }

    /// <summary>The WCAG 2 contrast ratio between two colours, from 1 (the same) to 21 (black on white).</summary>
    static double Contrast(Color a, Color b)
    {
        var (lighter, darker) = (Luminance(a), Luminance(b)) is var (x, y) && x > y ? (x, y) : (y, x);
        return (lighter + 0.05) / (darker + 0.05);
    }

    static double Luminance(Color c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);

    static double Linear(byte channel)
    {
        var c = channel / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
