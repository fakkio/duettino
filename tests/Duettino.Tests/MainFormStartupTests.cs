using System.Reflection;
using System.Windows.Forms;
using Duettino.Selection;
using static Duettino.Tests.HiddenMainForm;

namespace Duettino.Tests;

/// <summary>The window's device lists in a run, on devices set up by the test and a settings file of its own.</summary>
public sealed class MainFormStartupTests : IDisposable
{
    static readonly AudioEndpoint Headset = new("{headset-mic}", "Headset Microphone");
    static readonly AudioEndpoint Laptop = new("{laptop-mic}", "Microphone Array");
    static readonly AudioEndpoint UsbMic = new("{usb-mic}", "USB Microphone");
    static readonly AudioEndpoint Headphones = new("{headphones}", "Headphones");
    static readonly AudioEndpoint Speakers = new("{speakers}", "Speakers");
    static readonly AudioEndpoint Hdmi = new("{hdmi}", "HDMI Monitor");

    // Longer than the window waits for a burst of device notifications to end before reading the lists again.
    static readonly TimeSpan DeviceRefresh = TimeSpan.FromSeconds(1);

    readonly string folder = Path.Combine(Path.GetTempPath(), "duettino-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    string SettingsPath => Path.Combine(folder, "settings.json");

    [Fact]
    public void Each_list_starts_on_the_Windows_default_even_when_0_1_remembered_another_device()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(SettingsPath, SettingsTests.SettingsFrom0_1);
        var devices = new FakeDeviceCatalogue()
            .WithInputs(Headset, Laptop).WithDefaultInput(Laptop)
            .WithOutputs(Headphones, Speakers).WithDefaultOutput(Speakers);

        Run(() => new MainForm(() => devices, SettingsPath), form =>
        {
            var lists = Descendants(form).OfType<ComboBox>().ToList();

            Assert.Equal([Laptop, Speakers], lists.Select(l => l.SelectedItem));
            Assert.All(lists, l => Assert.True(l.Enabled));
            // Each Source is on its default as a plain preselection: no Fallback, whose notices name the chosen device.
            Assert.DoesNotContain(Descendants(form).OfType<Label>(), l => l.Text.Contains(Headset.Name) || l.Text.Contains(Headphones.Name));
        });
    }

    [Fact]
    public void A_device_picked_in_a_list_stays_picked_when_another_is_plugged_in_and_becomes_the_Windows_default()
    {
        var devices = new FakeDeviceCatalogue()
            .WithInputs(Headset, Laptop).WithDefaultInput(Laptop)
            .WithOutputs(Speakers).WithDefaultOutput(Speakers);

        Run(() => new MainForm(() => devices, SettingsPath), form =>
        {
            var input = Descendants(form).OfType<ComboBox>().First();
            Pick(input, Headset);

            devices.WithInputs(Headset, Laptop, UsbMic).WithDefaultInput(UsbMic);
            PumpMessages(DeviceRefresh);

            Assert.Equal([Headset, Laptop, UsbMic], input.Items.Cast<AudioEndpoint>());
            Assert.Equal(Headset, input.SelectedItem);
        });
    }

    [Fact]
    public void With_nothing_picked_a_list_follows_the_Windows_default_as_it_moves()
    {
        var devices = new FakeDeviceCatalogue()
            .WithInputs(Laptop).WithDefaultInput(Laptop)
            .WithOutputs(Speakers).WithDefaultOutput(Speakers);

        Run(() => new MainForm(() => devices, SettingsPath), form =>
        {
            devices.WithOutputs(Speakers, Hdmi).WithDefaultOutput(Hdmi);
            PumpMessages(DeviceRefresh);

            Assert.Equal(Hdmi, Descendants(form).OfType<ComboBox>().Last().SelectedItem);
        });
    }

    /// <summary>The user picks <paramref name="endpoint"/> in <paramref name="list"/>, as a click in it would.</summary>
    static void Pick(ComboBox list, AudioEndpoint endpoint)
    {
        list.SelectedItem = endpoint;
        // Only the user's own pick raises SelectionChangeCommitted, not a selection set in code.
        typeof(ComboBox)
            .GetMethod("OnSelectionChangeCommitted", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(list, [EventArgs.Empty]);
    }
}
