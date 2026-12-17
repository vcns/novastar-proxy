using Microsoft.Win32;

namespace NovaStarProxy.Setup;

/// <summary>
/// Where Setup installs NovaStar Proxy (installer/NovaStarProxy.iss), and the registry values it leaves for the
/// program: HKLM\SOFTWARE\VCNS\NovaStarProxy, InstallDir and CheckForUpdates.
/// </summary>
internal static class Installation
{
    public const string RegistryKey = @"SOFTWARE\VCNS\NovaStarProxy";
    public const string ProgramFileName = "NovaStarProxy.exe";

    /// <summary>
    /// Where the 1.0 and 1.1 installation guides said to copy the program, and where server mode puts its own copy
    /// when the program runs from a folder standard users can change. Setup moves both to the installed program.
    /// </summary>
    public static string LegacyDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NovaStar Proxy");

    /// <summary>True for this copy if Setup installed it and its "Check for new versions" option is on.</summary>
    public static bool ChecksForUpdates()
    {
        using var key = Registry.LocalMachine.OpenSubKey(RegistryKey);
        if (key?.GetValue("InstallDir") is not string installDir || key.GetValue("CheckForUpdates") is not int check)
            return false;
        return check == 1 && SamePath(Path.GetDirectoryName(Environment.ProcessPath), installDir);
    }

    public static bool SamePath(string? a, string? b) =>
        a is not null && b is not null
        && string.Equals(Normalise(a), Normalise(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>True if <paramref name="path"/> is inside Program Files, which standard users can't change.</summary>
    public static bool IsInProgramFiles(string path)
    {
        var programFiles = Normalise(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        return programFiles.Length > 0 && Normalise(path).StartsWith(programFiles + '\\', StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalise(string path) => Path.GetFullPath(path).TrimEnd('\\');
}
