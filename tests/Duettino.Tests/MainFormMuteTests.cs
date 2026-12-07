using System.Reflection;
using System.Windows.Forms;
using Duettino.Engine;
using Duettino.Resources;
using static Duettino.Tests.HiddenMainForm;

namespace Duettino.Tests;

/// <summary>
/// The "Don't record" toggles, in a window with no device at all: Record then records silence without opening any,
/// into a folder of the test's own.
/// </summary>
public sealed class MainFormMuteTests : IDisposable
{
    // A Recording of silence stops, and is finalized, well within this.
    static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(20);

    readonly string folder = Path.Combine(Path.GetTempPath(), "duettino-tests", Guid.NewGuid().ToString("N"));

    public MainFormMuteTests() => new Settings(folder).Save(SettingsPath);

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    string SettingsPath => Path.Combine(folder, "settings.json");

    void RunForm(Action<MainForm> test) => Run(() => new MainForm(() => new FakeDeviceCatalogue(), SettingsPath), test);

    [Fact]
    public void The_toggles_can_be_pressed_only_while_recording() => RunForm(form =>
    {
        Assert.All(Toggles(form), t => Assert.False(t.Enabled));

        Record(form);
        Assert.All(Toggles(form), t => Assert.True(t.Enabled));

        StopAndWait(form);
        Assert.All(Toggles(form), t => Assert.False(t.Enabled));
    });

    [Fact]
    public void Pressing_a_toggle_shows_its_Source_not_recorded_by_its_state_its_label_its_meter_and_a_text() => RunForm(form =>
    {
        Record(form);
        var input = Toggle(form, Source.Input);
        Assert.Equal(Strings.DontRecordInputButton, input.Text);

        Press(input);

        Assert.True(input.Checked);
        Assert.Equal(Strings.InputNotRecordedButton, input.Text);
        Assert.True(Meter(form, Source.Input).NotRecorded);
        Assert.Contains(Descendants(form).OfType<Label>(), l => l.Text == Strings.InputNotRecordedMeter);
        // The Output carries on as it was.
        Assert.False(Toggle(form, Source.Output).Checked);
        Assert.False(Meter(form, Source.Output).NotRecorded);

        Press(input);

        Assert.False(input.Checked);
        Assert.Equal(Strings.DontRecordInputButton, input.Text);
        Assert.False(Meter(form, Source.Input).NotRecorded);
        Assert.DoesNotContain(Descendants(form).OfType<Label>(), l => l.Text == Strings.InputNotRecordedMeter);
        StopAndWait(form);
    });

    [Fact]
    public void Every_Recording_starts_with_both_Sources_recorded_and_nothing_about_it_is_remembered() => RunForm(form =>
    {
        var settingsBefore = File.ReadAllText(SettingsPath);
        Record(form);
        foreach (var toggle in Toggles(form)) Press(toggle);

        StopAndWait(form);
        Assert.All(Toggles(form), t => Assert.False(t.Checked));
        Assert.All(Descendants(form).OfType<LevelMeter>(), m => Assert.False(m.NotRecorded));

        Record(form);
        Assert.All(Toggles(form), t => Assert.False(t.Checked));
        StopAndWait(form);
        Assert.Equal(settingsBefore, File.ReadAllText(SettingsPath));
    });

    [Fact]
    public void The_toggles_are_reached_with_the_keyboard_and_tell_screen_readers_their_name_and_state() => RunForm(form =>
    {
        Record(form);
        var input = Toggle(form, Source.Input);
        var output = Toggle(form, Source.Output);

        Assert.All(Toggles(form), t => Assert.True(t.TabStop));
        Assert.Equal(AccessibleRole.CheckButton, input.AccessibilityObject.Role);
        Assert.Equal(Strings.DontRecordInputButton, input.AccessibilityObject.Name);
        Assert.Equal(Strings.DontRecordOutputButton, output.AccessibilityObject.Name);
        Assert.Equal(Strings.InputMuteTip, input.AccessibilityObject.Description);
        Assert.False(input.AccessibilityObject.State.HasFlag(AccessibleStates.Checked));

        Press(input);

        Assert.Equal(Strings.InputNotRecordedButton, input.AccessibilityObject.Name);
        Assert.True(input.AccessibilityObject.State.HasFlag(AccessibleStates.Checked));
        StopAndWait(form);
    });

    static List<MuteButton> Toggles(MainForm form) => [.. Descendants(form).OfType<MuteButton>()];

    static MuteButton Toggle(MainForm form, Source source) => Toggles(form).Single(t => t.Source == source);

    /// <summary><paramref name="source"/>'s level meter: the window lays out the Input's first.</summary>
    static LevelMeter Meter(MainForm form, Source source) =>
        Descendants(form).OfType<LevelMeter>().ElementAt(source == Source.Input ? 0 : 1);

    static Button RecordButton(MainForm form) =>
        Descendants(form).OfType<Button>().Single(b => b.Text == Strings.RecordButton || b.Text == Strings.StopButton);

    static void Record(MainForm form)
    {
        var button = RecordButton(form);
        Assert.Equal(Strings.RecordButton, button.Text);
        Click(button);
        Assert.Equal(Strings.StopButton, button.Text);
    }

    /// <summary>Clicks Stop and runs the window's messages until the Recording is finalized and Record is back.</summary>
    static void StopAndWait(MainForm form)
    {
        var button = RecordButton(form);
        Click(button);
        var until = DateTime.UtcNow + StopTimeout;
        while (!(button.Enabled && button.Text == Strings.RecordButton))
        {
            Assert.True(DateTime.UtcNow < until, "the Recording didn't finish stopping");
            PumpMessages(TimeSpan.FromMilliseconds(50));
        }
    }

    /// <summary>The user presses <paramref name="toggle"/>, as a click or the space bar would.</summary>
    static void Press(MuteButton toggle) => Click(toggle);

    /// <summary>A click on <paramref name="control"/>: PerformClick does nothing in a window that isn't shown.</summary>
    static void Click(Control control) =>
        control.GetType().GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(EventArgs)])!.Invoke(control, [EventArgs.Empty]);
}
