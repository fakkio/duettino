using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace Duettino;

/// <summary>
/// A Source's level meter: a bar on a 60 dB scale that jumps up to each new peak and falls back gradually, so speech
/// reads as a steady movement rather than a flicker. At its right end, apart from the bar, a square clip lamp lights up
/// when the Source is about to clip.
/// </summary>
sealed class LevelMeter : Control
{
    /// <summary>How often <see cref="ShowPeak"/> is meant to be called: about 10 times per second.</summary>
    public const int RefreshIntervalMs = 100;

    const double RangeDb = 60;

    /// <summary>How far the bar falls at each <see cref="ShowPeak"/> without a louder peak: empty from full scale in 2 s.</summary>
    const double FallDbPerShow = 60.0 / (2000 / RefreshIntervalMs);

    /// <summary>A peak this close to full scale makes the meter hot: the Source is about to clip.</summary>
    const double HotDb = -1;

    /// <summary>
    /// The bar and the clip lamp when hot: a dark red, far darker than either Source's colour, so it reads apart from
    /// the orange even without its hue. The lamp lighting up tells it apart by shape too.
    /// </summary>
    public static readonly Color HotColour = Color.DarkRed;

    double levelDb = -RangeDb;

    /// <param name="barColour">The bar's colour, its Source's (<see cref="SourceColours"/>).</param>
    public LevelMeter(Color barColour)
    {
        BarColour = barColour;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
    }

    /// <summary>
    /// The hatch of the bar while its Source is left out of the Recording: Windows' grey text, about 4:1 against
    /// the track (WCAG asks 3:1 of graphics), so it still reads as a level, but in stripes, not its Source's colour.
    /// </summary>
    public static readonly Color NotRecordedColour = SystemColors.GrayText;

    bool notRecorded;

    public Color BarColour { get; }

    /// <summary>
    /// Whether the Source is left out of the Recording: the bar still shows its level, so speaking while muted shows,
    /// but hatched in grey instead of its colour.
    /// </summary>
    [DefaultValue(false)]
    public bool NotRecorded
    {
        get => notRecorded;
        set
        {
            if (value == notRecorded) return;
            notRecorded = value;
            Invalidate();
        }
    }

    /// <summary>Whether the bar is within 1 dB of full scale: the Source is about to clip.</summary>
    public bool IsHot => levelDb >= HotDb;

    /// <summary>How much of the bar is filled, from 0 (-60 dBFS or below) to 1 (full scale).</summary>
    public double Fraction => (levelDb + RangeDb) / RangeDb;

    /// <summary>Shows the latest <paramref name="peak"/> (full scale is 1); call it every <see cref="RefreshIntervalMs"/>.</summary>
    public void ShowPeak(float peak)
    {
        double peakDb = peak > 0 ? Math.Clamp(20 * Math.Log10(peak), -RangeDb, 0) : -RangeDb;
        Set(Math.Max(peakDb, levelDb - FallDbPerShow));
    }

    /// <summary>Empties the bar at once.</summary>
    public void Reset() => Set(-RangeDb);

    void Set(double db)
    {
        if (db == levelDb) return;
        levelDb = db;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        // The lamp is a square as tall as the meter, set apart from the track by a gap of the window's background.
        var bounds = ClientRectangle;
        int lampWidth = Math.Min(bounds.Height, bounds.Width);
        int gap = Math.Max(1, bounds.Height / 3);
        var lamp = bounds with { X = bounds.Right - lampWidth, Width = lampWidth };
        var track = bounds with { Width = Math.Max(0, lamp.X - gap - bounds.X) };

        using var background = new SolidBrush(BackColor);
        using var empty = new SolidBrush(SystemColors.ControlLight);
        using var hot = new SolidBrush(HotColour);
        e.Graphics.FillRectangle(background, bounds);
        e.Graphics.FillRectangle(empty, track);
        e.Graphics.FillRectangle(IsHot ? hot : empty, lamp);

        int filled = (int)Math.Round(track.Width * Fraction);
        if (filled == 0) return;
        // Not recorded, the clip lamp still warns, but the bar stays hatched: what it shows isn't in the Recording.
        using Brush bar = NotRecorded
            ? new HatchBrush(HatchStyle.WideUpwardDiagonal, NotRecordedColour, SystemColors.ControlLight)
            : new SolidBrush(BarColour);
        e.Graphics.FillRectangle(IsHot && !NotRecorded ? hot : bar, track with { Width = filled });
    }
}
