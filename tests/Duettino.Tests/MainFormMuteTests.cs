using System.Reflection;
using System.Windows.Forms;
using Duettino.Engine;
using Duettino.Resources;
using static Duettino.Tests.HiddenMainForm;

namespace Duettino.Tests;

/// <summary>
/// The "Don't record" toggles, in a window with no device at all: Record then records silence without opening any,
/// into a folder of the test's own. What a muted Source writes is the engine's, tested on the Recording itself.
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
    public void The_toggles_can_be_pressed_before_during_and_after_a_Recording() => RunForm(form =>
    {
        Assert.All(Toggles(form), t => Assert.True(t.Enabled));

        Record(form);
        Assert.All(Toggles(form), t => Assert.True(t.Enabled));

        StopAndWait(form);
        Assert.All(Toggles(form), t => Assert.True(t.Enabled));
    });

    [Fact]
    public void Pressing_a_toggle_shows_its_Source_not_recorded_by_its_state_its_icon_its_name_and_its_meter() => RunForm(form =>
    {
        Record(form);
        var input = Toggle(form, Source.Input);
        Assert.Equal(Strings.DontRecordInputButton, input.AccessibleName);

        var recordedIcon = input.Text;
        Press(input);

        Assert.True(input.Checked);
        Assert.NotEqual(recordedIcon, input.Text);
        Assert.Equal(Strings.InputNotRecordedButton, input.AccessibleName);
        Assert.True(Meter(form, Source.Input).NotRecorded);
        // The Output carries on as it was.
        Assert.False(Toggle(form, Source.Output).Checked);
        Assert.False(Meter(form, Source.Output).NotRecorded);

        Press(input);

        Assert.False(input.Checked);
        Assert.Equal(Strings.DontRecordInputButton, input.AccessibleName);
        Assert.False(Meter(form, Source.Input).NotRecorded);
        StopAndWait(form);
    });

    [Fact]
    public void A_toggle_pressed_before_Record_holds_through_the_Recording() => RunForm(form =>
    {
        var input = Toggle(form, Source.Input);
        Press(input);

        Record(form);

        Assert.True(input.Checked);
        Assert.True(Meter(form, Source.Input).NotRecorded);
        Assert.False(Toggle(form, Source.Output).Checked);
        StopAndWait(form);
    });

    [Fact]
    public void Stop_unpresses_both_toggles_and_nothing_about_them_is_remembered() => RunForm(form =>
    {
        // A mute forgotten from one Recording would leave the next one silent.
        var settingsBefore = File.ReadAllText(SettingsPath);
        Record(form);
        foreach (var toggle in Toggles(form)) Press(toggle);

        StopAndWait(form);

        Assert.All(Toggles(form), t => Assert.False(t.Checked));
        Assert.All(Descendants(form).OfType<LevelMeter>(), m => Assert.False(m.NotRecorded));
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
