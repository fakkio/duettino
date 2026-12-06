namespace Duettino.Tests;

public sealed class SettingsTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), "duettino-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    string SettingsPath => Path.Combine(folder, "Duettino", "settings.json");

    [Fact]
    public void The_destination_folder_survives_a_restart()
    {
        var saved = new Settings(@"D:\Calls");

        saved.Save(SettingsPath);

        Assert.Equal(saved, Settings.Load(SettingsPath));
    }

    [Fact]
    public void Without_a_settings_file_Recording_files_go_to_Documents_Duettino()
    {
        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Duettino"),
            Settings.Load(SettingsPath).Folder);
    }

    // Up to 0.1.x the chosen Input and Output were remembered too; now each run starts on the Windows defaults.
    internal const string SettingsFrom0_1 = """
        { "Input": { "Id": "{headset-mic}", "Name": "Headset Microphone" },
          "Output": { "Id": "{headphones}", "Name": "Headphones" },
          "Folder": "D:\\Calls" }
        """;

    [Fact]
    public void A_settings_file_from_0_1_with_the_chosen_devices_still_gives_its_folder()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, SettingsFrom0_1);

        Assert.Equal(new Settings(@"D:\Calls"), Settings.Load(SettingsPath));
    }

    [Fact]
    public void Saving_a_settings_file_from_0_1_again_leaves_the_chosen_devices_out()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, SettingsFrom0_1);

        Settings.Load(SettingsPath).Save(SettingsPath);

        var saved = File.ReadAllText(SettingsPath);
        Assert.DoesNotContain("Input", saved);
        Assert.DoesNotContain("Output", saved);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ not json")]
    [InlineData("[1, 2, 3]")]
    [InlineData("null")]
    [InlineData("""{ "Input": { "Name": "no id" }, "Folder": 42 }""")]
    [InlineData("""{ "Folder": "" }""")]
    public void A_corrupt_settings_file_falls_back_to_the_defaults(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, content);

        Assert.Equal(Settings.Load(Path.Combine(folder, "missing.json")), Settings.Load(SettingsPath));
    }
}
