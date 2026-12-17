using System.Text.Json;

namespace NovaStarProxy.Updates;

/// <summary>
/// What the update check remembers for this Windows user, in %LOCALAPPDATA%\NovaStarProxy: the version they chose
/// to skip, and its own log.
/// </summary>
internal sealed class UpdateState(string folder)
{
    private string StateFile => Path.Combine(folder, "updates.json");
    private string LogFile => Path.Combine(folder, "logs", "updates.log");

    public Version? SkippedVersion
    {
        get
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(StateFile));
                return document.RootElement.TryGetProperty("skippedVersion", out var value)
                    && Version.TryParse(value.GetString(), out var version) ? version : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
            {
                return null;
            }
        }
    }

    public void Skip(Version version)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(StateFile, JsonSerializer.Serialize(new { skippedVersion = version.ToString(3) }));
            Log($"Version {version.ToString(3)} will not be offered again.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log($"Couldn't remember to skip version {version.ToString(3)}: {ex.Message}");
        }
    }

    public void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);
            File.AppendAllText(LogFile, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Logging is best effort.
        }
    }
}
