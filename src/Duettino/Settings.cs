using System.Text.Json;

namespace Duettino;

/// <summary>
/// What Duettino remembers between runs: the destination folder. The chosen Input and Output are not remembered (see
/// ADR-0009): each run starts on the Windows defaults; a settings file from 0.1.x that still has them loads fine.
/// </summary>
sealed record Settings(string Folder)
{
    /// <summary>The settings file, under %AppData%\Duettino.</summary>
    public static readonly string DefaultPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Duettino", "settings.json");

    static readonly string DefaultFolder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Duettino");

    /// <summary>Reads the settings; whatever is missing, unreadable or invalid falls back to its default.</summary>
    public static Settings Load(string path)
    {
        Settings? read;
        try
        {
            read = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            read = null;
        }
        return new Settings(string.IsNullOrWhiteSpace(read?.Folder) ? DefaultFolder : read.Folder);
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this));
    }
}
