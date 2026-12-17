using System.Text.Json;

namespace NovaStarProxy.Updates;

/// <summary>A release that can be installed: its version, release page, Setup and checksums.</summary>
internal sealed record UpdateOffer(Version Version, Uri ReleasePage, string SetupName, Uri SetupUrl, Uri ChecksumsUrl);

/// <summary>Reads NovaStar Proxy's releases on GitHub, as the release job in .github/workflows/build.yml publishes them.</summary>
internal static class ReleaseFeed
{
    public static readonly Uri LatestRelease = new("https://api.github.com/repos/vcns/novastar-proxy/releases/latest");
    public const string ChecksumsName = "SHA256SUMS.txt";

    public static string SetupNameFor(Version version) => $"NovaStarProxy-{version.ToString(3)}-setup.exe";

    /// <summary>
    /// Reads GitHub's latest-release JSON. Null unless it's a published release tagged v<i>major.minor.patch</i> with
    /// Setup and the checksums, both downloaded from github.com over HTTPS.
    /// </summary>
    public static UpdateOffer? Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var release = document.RootElement;
        if (IsTrue(release, "draft") || IsTrue(release, "prerelease"))
            return null;
        if (!TryParseVersion(Text(release, "tag_name"), out var version)
            || !Uri.TryCreate(Text(release, "html_url"), UriKind.Absolute, out var page)
            || !release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return null;

        var setupName = SetupNameFor(version);
        Uri? setup = null, checksums = null;
        foreach (var asset in assets.EnumerateArray())
        {
            var name = Text(asset, "name");
            if (!Uri.TryCreate(Text(asset, "browser_download_url"), UriKind.Absolute, out var url) || !IsGitHub(url))
                continue;
            if (name == setupName)
                setup = url;
            else if (name == ChecksumsName)
                checksums = url;
        }
        return setup is null || checksums is null ? null : new UpdateOffer(version, page, setupName, setup, checksums);
    }

    /// <summary>Reads a tag such as "v1.2.3".</summary>
    public static bool TryParseVersion(string? tag, out Version version)
    {
        version = new Version();
        var parts = tag is ['v', .. var rest] ? rest.Split('.') : [];
        if (parts.Length != 3 || !parts.All(p => p.Length > 0 && p.All(char.IsAsciiDigit)) || !Version.TryParse(tag![1..], out var parsed))
            return false;
        version = parsed;
        return true;
    }

    /// <summary>The program's own version as major.minor.patch, comparable with release versions.</summary>
    public static Version Normalise(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));

    /// <summary>The SHA-256, in lower case, that a SHA256SUMS.txt lists for <paramref name="fileName"/>, or null.</summary>
    public static string? Sha256Of(string checksums, string fileName)
    {
        foreach (var line in checksums.Split('\n'))
        {
            var text = line.Trim();
            var space = text.IndexOfAny([' ', '\t']);
            if (space != 64)
                continue;
            var hash = text[..64];
            var name = text[space..].TrimStart(' ', '\t', '*');
            if (name == fileName && hash.All(char.IsAsciiHexDigit))
                return hash.ToLowerInvariant();
        }
        return null;
    }

    private static bool IsGitHub(Uri url) =>
        url.Scheme == Uri.UriSchemeHttps && string.Equals(url.Host, "github.com", StringComparison.OrdinalIgnoreCase);

    private static bool IsTrue(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;

    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
