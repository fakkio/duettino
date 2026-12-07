using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

using static Duettino.Tests.HiddenMainForm;

namespace Duettino.Tests;

/// <summary>
/// The window moved to a screen with another DPI, as Windows tells it (WM_DPICHANGED): a real move needs two screens.
/// It isn't shown, since that would offer Recovery for the user's own files, except off every screen, in a folder of
/// the test's own, where being shown is the point.
/// </summary>
public sealed class MainFormDpiTests
{
    // The width of the device lists, the meters and the folder path at 96 DPI (MainForm.FieldWidth).
    const int FieldWidthAt96Dpi = 320;

    /// <remarks>
    /// The window is created on the primary screen, so this only fails on the bug (sizes left at 96 DPI) when that screen
    /// is above 100% scaling: a test can't start the window at another DPI. At 100% it passes trivially.
    /// </remarks>
    [Fact]
    public void Started_on_a_screen_above_100_percent_the_fields_are_scaled_to_it() => HiddenMainForm.Run(form =>
    {
        var expected = FieldWidthAt96Dpi * form.DeviceDpi / 96.0;
        var fields = Descendants(form).Where(c => c is ComboBox or LevelMeter).ToList();

        Assert.NotEmpty(fields);
        foreach (var field in fields)
            Assert.InRange(field.Width, expected * 0.9, expected * 1.1);
    });

    [Fact]
    public void Moving_to_a_screen_with_another_DPI_and_back_leaves_the_window_as_it_was() => HiddenMainForm.Run(form =>
    {
        var home = form.DeviceDpi;
        var away = AnotherDpi(home);
        var before = Layout(form);

        for (var trip = 0; trip < 3; trip++)
        {
            ChangeDpi(form, away);
            ChangeDpi(form, home);
        }

        Assert.Equal(before, Layout(form));
    });

    [Fact]
    public void On_a_screen_with_another_DPI_the_fields_grow_with_it_and_nothing_overlaps() => HiddenMainForm.Run(form =>
    {
        var fields = Descendants(form).Where(c => c is ComboBox or LevelMeter).ToList();
        var before = fields.ToDictionary(c => c, c => c.Size);
        var firstLabel = Descendants(form).OfType<Label>().First();
        int Inset() => form.PointToClient(firstLabel.Parent!.PointToScreen(firstLabel.Location)).X;
        var inset = Inset();
        var away = AnotherDpi(form.DeviceDpi);
        var ratio = away / (double)form.DeviceDpi;

        ChangeDpi(form, away);

        Assert.InRange(Inset(), inset * ratio * 0.9, inset * ratio * 1.1);
        foreach (var field in fields)
        {
            Assert.InRange(field.Width, before[field].Width * ratio * 0.9, before[field].Width * ratio * 1.1);
            // A list's height follows its font, which has a floor at low DPI: going down it only has to shrink.
            var tallest = ratio < 1 ? before[field].Height - 1 : before[field].Height * ratio * 1.1;
            Assert.InRange(field.Height, before[field].Height * ratio * 0.75, tallest);
        }
        var shown = Descendants(form).Where(c => c.Visible && !c.Bounds.Size.IsEmpty).ToList();
        foreach (var a in shown)
            foreach (var b in shown.Where(b => b != a && b.Parent == a.Parent))
                Assert.False(a.Bounds.IntersectsWith(b.Bounds), $"{a.GetType().Name} {a.Bounds} overlaps {b.GetType().Name} {b.Bounds}");
    });

    /// <remarks>
    /// Dragged across two screens, the window gets a DPI change as soon as most of it is on the other one, with a rect
    /// Windows scaled around the pointer. If the window then sized itself to its contents instead, most of it could
    /// land back on the first screen: another DPI change, and so on, bouncing until the mouse is released.
    /// </remarks>
    [Fact]
    public void Dragged_to_a_screen_with_another_DPI_the_window_keeps_the_size_Windows_suggests_until_dropped() => HiddenMainForm.Run(form =>
    {
        var home = form.DeviceDpi;
        var natural = form.Size;
        var away = AnotherDpi(home);

        SendMessage(form.Handle, WM_ENTERSIZEMOVE, 0, 0);
        var suggested = ChangeDpi(form, away);
        Assert.Equal(suggested, form.Size);
        suggested = ChangeDpi(form, home);
        Assert.Equal(suggested, form.Size);
        SendMessage(form.Handle, WM_EXITSIZEMOVE, 0, 0);
        Application.DoEvents();

        // Dropped: back to its own size, the one it has on this screen.
        Assert.Equal(natural, form.Size);
    });

    /// <remarks>
    /// WinForms rescales a control's own font as soon as Windows announces another DPI, before the window moves: with
    /// one of their own, the toggles grew on the spot, and Win+Right left the window zoomed where it was instead of
    /// moving it to the next screen. Windows' own move to the next screen can't be driven from a test (it ignores a
    /// simulated Win key), so this holds the cause instead: the toggles keep the window's font.
    /// </remarks>
    [Fact]
    public void The_Dont_record_toggles_have_no_font_of_their_own_for_WinForms_to_rescale_early() => HiddenMainForm.Run(form =>
    {
        var toggles = Descendants(form).OfType<MuteButton>().ToList();

        Assert.NotEmpty(toggles);
        Assert.All(toggles, t => Assert.Same(form.Font, t.Font));
    });

    /// <remarks>
    /// An icon left at its 96 DPI size makes the window come out of a DPI change at a size other than the one Windows
    /// suggested; dragged across two screens, it then bounces between their DPIs.
    /// </remarks>
    [Fact]
    public void On_a_screen_with_another_DPI_the_Dont_record_toggles_and_their_icons_grow_with_it() => HiddenMainForm.Run(form =>
    {
        var toggles = Descendants(form).OfType<MuteButton>().ToList();
        var before = toggles.ToDictionary(t => t, t => (Bounds: t.Size, Points: t.IconFont.Size));
        var away = AnotherDpi(form.DeviceDpi);
        var ratio = away / (double)form.DeviceDpi;

        ChangeDpi(form, away);

        Assert.NotEmpty(toggles);
        foreach (var toggle in toggles)
        {
            Assert.InRange(toggle.IconFont.Size, before[toggle].Points * ratio * 0.9, before[toggle].Points * ratio * 1.1);
            Assert.InRange(toggle.Width, before[toggle].Bounds.Width * ratio * 0.8, before[toggle].Bounds.Width * ratio * 1.2);
            Assert.InRange(toggle.Height, before[toggle].Bounds.Height * ratio * 0.8, before[toggle].Bounds.Height * ratio * 1.2);
        }
    });

    /// <remarks>
    /// While the window rescales it isn't drawn (WM_SETREDRAW), so its controls don't flash as black rectangles for a
    /// frame; that flash can only be checked by eye. Turning drawing off clears the window's WS_VISIBLE, so this holds
    /// that it comes back: left off, the window would stay on screen as a ghost, never repainted and clicked through.
    /// The window is shown off every screen, in a folder of its own, so it offers no Recovery of the user's files.
    /// </remarks>
    [Fact]
    public void A_shown_window_is_drawn_again_once_moved_to_a_screen_with_another_DPI()
    {
        var folder = Path.Combine(Path.GetTempPath(), "duettino-tests", Guid.NewGuid().ToString("N"));
        var settingsPath = Path.Combine(folder, "settings.json");
        new Settings(folder).Save(settingsPath);
        try
        {
            HiddenMainForm.Run(() => new MainForm(() => new FakeDeviceCatalogue(), settingsPath), form =>
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-32000, -32000);
                form.ShowInTaskbar = false;
                form.Show();
                Application.DoEvents();

                ChangeDpi(form, AnotherDpi(form.DeviceDpi));

                Assert.True(IsWindowVisible(form.Handle));
                form.Hide();
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <remarks>Turning drawing back on sets WS_VISIBLE whatever it was: a hidden window must not come out shown.</remarks>
    [Fact]
    public void A_hidden_window_stays_hidden_through_a_DPI_change() => HiddenMainForm.Run(form =>
    {
        ChangeDpi(form, AnotherDpi(form.DeviceDpi));

        Assert.False(IsWindowVisible(form.Handle));
    });

    /// <summary>A DPI to move to that differs a lot from <paramref name="home"/>: 250% up from a low one, 100% down from a high one.</summary>
    static int AnotherDpi(int home) => home >= 192 ? 96 : home * 5 / 2;

    const int WM_ENTERSIZEMOVE = 0x0231, WM_EXITSIZEMOVE = 0x0232;

    /// <summary>
    /// What Windows sends when the window moves to a screen at <paramref name="dpi"/>: the window, resized in
    /// proportion. Returns the size it suggested.
    /// </summary>
    static Size ChangeDpi(Form form, int dpi)
    {
        const int WM_DPICHANGED = 0x02E0;
        var ratio = dpi / (double)form.DeviceDpi;
        var suggested = new Rect(form.Left, form.Top, form.Left + (int)(form.Width * ratio), form.Top + (int)(form.Height * ratio));
        var size = new Size(suggested.Right - suggested.Left, suggested.Bottom - suggested.Top);
        SendMessage(form.Handle, WM_DPICHANGED, (dpi << 16) | dpi, ref suggested);
        Application.DoEvents();
        return size;
    }

    static string Layout(Form form)
    {
        var text = new StringBuilder($"window {form.ClientSize}\n");
        foreach (var control in Descendants(form)) text.Append($"{control.GetType().Name} {control.Bounds}\n");
        return text.ToString();
    }

    [StructLayout(LayoutKind.Sequential)]
    record struct Rect(int Left, int Top, int Right, int Bottom);

    [DllImport("user32.dll")]
    static extern nint SendMessage(nint hWnd, int msg, nint wParam, ref Rect lParam);

    [DllImport("user32.dll")]
    static extern nint SendMessage(nint hWnd, int msg, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(nint hWnd);
}
