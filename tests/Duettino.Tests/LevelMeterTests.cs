using System.Drawing;
using Duettino.Engine;

namespace Duettino.Tests;

public sealed class LevelMeterTests
{
    static readonly Color Bar = SourceColours.For(Source.Input);

    [Fact]
    public void The_meter_reads_peaks_on_a_60_dB_scale()
    {
        using var meter = new LevelMeter(Bar);

        meter.ShowPeak(1f);
        Assert.Equal(1, meter.Fraction, 3);

        meter.Reset();
        meter.ShowPeak(0.1f); // -20 dBFS
        Assert.Equal(2 / 3.0, meter.Fraction, 3);

        meter.Reset();
        meter.ShowPeak(0.001f); // -60 dBFS
        Assert.Equal(0, meter.Fraction, 3);

        meter.ShowPeak(0f);
        Assert.Equal(0, meter.Fraction, 3);
    }

    [Fact]
    public void A_peak_that_stops_falls_back_gradually_to_empty_within_two_seconds()
    {
        using var meter = new LevelMeter(Bar);
        meter.ShowPeak(1f);

        meter.ShowPeak(0f);
        Assert.InRange(meter.Fraction, 0.5, 0.99);

        for (int update = 1; update < 20; update++) meter.ShowPeak(0f);
        Assert.Equal(0, meter.Fraction, 3);
    }

    [Fact]
    public void A_louder_peak_shows_at_once()
    {
        using var meter = new LevelMeter(Bar);
        meter.ShowPeak(0.001f);

        meter.ShowPeak(1f);

        Assert.Equal(1, meter.Fraction, 3);
    }

    [Fact]
    public void Reset_empties_the_meter()
    {
        using var meter = new LevelMeter(Bar);
        meter.ShowPeak(1f);

        meter.Reset();

        Assert.Equal(0, meter.Fraction, 3);
    }

    [Fact]
    public void The_meter_is_hot_within_1_dB_of_full_scale_and_cools_as_the_bar_falls()
    {
        using var meter = new LevelMeter(Bar);

        meter.ShowPeak(0.85f); // -1.4 dBFS
        Assert.False(meter.IsHot);

        meter.ShowPeak(0.9f); // -0.9 dBFS
        Assert.True(meter.IsHot);

        meter.ShowPeak(0f);
        Assert.False(meter.IsHot);

        meter.ShowPeak(1f);
        meter.Reset();
        Assert.False(meter.IsHot);
    }

    [Theory]
    [InlineData(0.1f)] // -20 dBFS
    [InlineData(0.85f)] // -1.4 dBFS, just below hot
    public void Below_hot_the_bar_shows_in_its_Source_colour_and_the_clip_lamp_stays_off(float peak) => Paint(peak, image =>
    {
        var middle = image.Height / 2;
        Assert.Equal(Bar.ToArgb(), image.GetPixel(1, middle).ToArgb());
        Assert.Equal(SystemColors.ControlLight.ToArgb(), image.GetPixel(image.Width - 1, middle).ToArgb());
    });

    /// <summary>Not by colour alone: a clip lamp lights up at the right end, apart from the bar, and the bar turns red.</summary>
    [Fact]
    public void Hot_lights_the_clip_lamp_and_turns_the_bar_red() => Paint(1f, image =>
    {
        var middle = image.Height / 2;
        Assert.Equal(LevelMeter.HotColour.ToArgb(), image.GetPixel(1, middle).ToArgb());
        Assert.Equal(LevelMeter.HotColour.ToArgb(), image.GetPixel(image.Width - 1, middle).ToArgb());
        // The lamp is a block of its own: the bar stops short of it.
        var row = Enumerable.Range(0, image.Width).Select(x => image.GetPixel(x, middle).ToArgb()).ToList();
        Assert.Contains(row, pixel => pixel != LevelMeter.HotColour.ToArgb());
    });

    /// <summary>
    /// Not by colour alone: the bar of a Source left out of the Recording is hatched in grey, a pattern, and still
    /// shows the level.
    /// </summary>
    [Fact]
    public void Not_recorded_the_bar_is_hatched_in_grey_instead_of_its_Source_colour() => Paint(0.1f, image =>
    {
        // The filled part: two thirds of the track, at -20 dBFS.
        var filled = Enumerable.Range(0, image.Width / 2).Select(x => image.GetPixel(x, image.Height / 2).ToArgb()).ToList();
        Assert.DoesNotContain(Bar.ToArgb(), filled);
        Assert.Contains(LevelMeter.NotRecordedColour.ToArgb(), filled);
        Assert.Contains(SystemColors.ControlLight.ToArgb(), filled);
    }, notRecorded: true);

    [Fact]
    public void Recorded_again_the_bar_is_back_in_its_Source_colour()
    {
        using var meter = new LevelMeter(Bar) { NotRecorded = true };

        meter.NotRecorded = false;

        Assert.False(meter.NotRecorded);
        Paint(0.1f, image => Assert.Equal(Bar.ToArgb(), image.GetPixel(1, image.Height / 2).ToArgb()));
    }

    /// <summary>Paints a meter at its 96 DPI size in the window after it shows <paramref name="peak"/>.</summary>
    static void Paint(float peak, Action<Bitmap> check, bool notRecorded = false)
    {
        using var meter = new LevelMeter(Bar) { Width = 320, Height = 6, NotRecorded = notRecorded };
        meter.ShowPeak(peak);
        using var image = new Bitmap(meter.Width, meter.Height);
        meter.DrawToBitmap(image, new Rectangle(Point.Empty, meter.Size));
        check(image);
    }
}
