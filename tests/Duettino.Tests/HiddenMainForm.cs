using System.Runtime.ExceptionServices;
using System.Windows.Forms;

namespace Duettino.Tests;

/// <summary>The main window, created and laid out on a UI thread of its own without being shown.</summary>
static class HiddenMainForm
{
    public static void Run(Action<MainForm> test) => Run(() => new MainForm(), test);

    public static void Run(Func<MainForm> create, Action<MainForm> test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); // as the app's manifest asks
                using var form = create();
                _ = form.Handle;
                form.PerformLayout();
                test(form);
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) ExceptionDispatchInfo.Throw(failure);
    }

    /// <summary>Every control inside <paramref name="parent"/>, at any depth, each before its own children.</summary>
    public static IEnumerable<Control> Descendants(Control parent) =>
        parent.Controls.Cast<Control>().SelectMany(c => Descendants(c).Prepend(c));

    /// <summary>
    /// Runs the window's messages for <paramref name="time"/>, as the app's message loop would: its timers tick.
    /// </summary>
    public static void PumpMessages(TimeSpan time)
    {
        var until = DateTime.UtcNow + time;
        while (DateTime.UtcNow < until)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
    }
}
