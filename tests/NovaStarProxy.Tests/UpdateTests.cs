using NovaStarProxy.Setup;
using NovaStarProxy.Updates;

namespace NovaStarProxy.Tests;

public sealed class UpdateTests
{
    // The shape of GitHub's latest-release response, cut down to the fields the update check reads.
    private static string Release(string tag, bool draft = false, bool prerelease = false, string host = "github.com", params string[] assets) =>
        $$"""
        {
          "tag_name": "{{tag}}",
          "html_url": "https://github.com/vcns/novastar-proxy/releases/tag/{{tag}}",
          "draft": {{(draft ? "true" : "false")}},
          "prerelease": {{(prerelease ? "true" : "false")}},
          "assets": [{{string.Join(",", assets.Select(name =>
              $$"""{"name": "{{name}}", "browser_download_url": "https://{{host}}/vcns/novastar-proxy/releases/download/{{tag}}/{{name}}"}"""))}}]
        }
        """;

    [Fact]
    public void Offers_a_release_with_Setup_and_checksums()
    {
        var offer = ReleaseFeed.Parse(Release("v1.2.3", assets: ["NovaStarProxy.exe", "NovaStarProxy-1.2.3-setup.exe", "SHA256SUMS.txt"]));

        Assert.NotNull(offer);
        Assert.Equal(new Version(1, 2, 3), offer.Version);
        Assert.Equal("NovaStarProxy-1.2.3-setup.exe", offer.SetupName);
        Assert.Equal("https://github.com/vcns/novastar-proxy/releases/download/v1.2.3/NovaStarProxy-1.2.3-setup.exe", offer.SetupUrl.AbsoluteUri);
        Assert.Equal("https://github.com/vcns/novastar-proxy/releases/download/v1.2.3/SHA256SUMS.txt", offer.ChecksumsUrl.AbsoluteUri);
        Assert.Equal("https://github.com/vcns/novastar-proxy/releases/tag/v1.2.3", offer.ReleasePage.AbsoluteUri);
    }

    [Fact]
    public void A_release_without_Setup_is_not_offered()
    {
        // Releases up to 1.1.2 have no Setup, so the update check ignores them.
        Assert.Null(ReleaseFeed.Parse(Release("v1.1.2",
            assets: ["NovaStarProxy-1.1.2-win-x64.zip", "NovaStarProxy.exe", "SHA256SUMS.txt", "vcom-test-signing.cer"])));
    }

    [Fact]
    public void Setup_must_be_the_one_for_the_release_version()
    {
        Assert.Null(ReleaseFeed.Parse(Release("v1.2.3", assets: ["NovaStarProxy-1.2.2-setup.exe", "SHA256SUMS.txt"])));
    }

    [Fact]
    public void A_release_without_checksums_is_not_offered()
    {
        Assert.Null(ReleaseFeed.Parse(Release("v1.2.3", assets: ["NovaStarProxy-1.2.3-setup.exe"])));
    }

    [Fact]
    public void Downloads_come_only_from_github_dot_com()
    {
        Assert.Null(ReleaseFeed.Parse(Release("v1.2.3", host: "example.com", assets: ["NovaStarProxy-1.2.3-setup.exe", "SHA256SUMS.txt"])));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Drafts_and_prereleases_are_not_offered(bool draft, bool prerelease)
    {
        Assert.Null(ReleaseFeed.Parse(Release("v1.2.3", draft, prerelease, assets: ["NovaStarProxy-1.2.3-setup.exe", "SHA256SUMS.txt"])));
    }

    [Theory]
    [InlineData("v1.2.3", true)]
    [InlineData("v10.20.30", true)]
    [InlineData("1.2.3", false)]
    [InlineData("v1.2", false)]
    [InlineData("v1.2.3.4", false)]
    [InlineData("v1.2.3-beta", false)]
    [InlineData("v1.-2.3", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_version_tags_are_releases(string? tag, bool valid)
    {
        Assert.Equal(valid, ReleaseFeed.TryParseVersion(tag, out _));
    }

    [Fact]
    public void The_program_version_compares_with_release_versions()
    {
        // The assembly version has four parts (1.2.0.0); release tags have three.
        Assert.Equal(new Version(1, 2, 0), ReleaseFeed.Normalise(new Version(1, 2, 0, 0)));
        Assert.True(new Version(1, 2, 1) > ReleaseFeed.Normalise(new Version(1, 2, 0, 0)));
        Assert.False(new Version(1, 2, 0) > ReleaseFeed.Normalise(new Version(1, 2, 0, 0)));
        Assert.Equal(new Version(1, 2, 0), ReleaseFeed.Normalise(new Version(1, 2)));
    }

    [Fact]
    public void Reads_the_checksum_of_a_file()
    {
        // As the build writes it: "<sha256> *<name>", LF line endings.
        var sums = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef *NovaStarProxy-1.2.3-setup.exe\n"
            + "FEDCBA9876543210FEDCBA9876543210FEDCBA9876543210FEDCBA9876543210 *NovaStarProxy.exe\n";

        Assert.Equal("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
            ReleaseFeed.Sha256Of(sums, "NovaStarProxy-1.2.3-setup.exe"));
        Assert.Equal("fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210",
            ReleaseFeed.Sha256Of(sums, "NovaStarProxy.exe"));
        Assert.Null(ReleaseFeed.Sha256Of(sums, "NovaStarProxy-1.2.4-setup.exe"));
        Assert.Null(ReleaseFeed.Sha256Of(sums, "Setup.exe"));
    }

    [Fact]
    public void Reads_checksums_written_with_two_spaces_or_CRLF()
    {
        var sums = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  a.exe\r\nnot a checksum line\r\n";

        Assert.Equal("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", ReleaseFeed.Sha256Of(sums, "a.exe"));
    }

    [Fact]
    public void A_malformed_checksum_is_ignored()
    {
        Assert.Null(ReleaseFeed.Sha256Of("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdeX *a.exe\n", "a.exe"));
        Assert.Null(ReleaseFeed.Sha256Of("0123 *a.exe\n", "a.exe"));
    }

    [Fact]
    public void Skipping_a_version_is_remembered()
    {
        var folder = Path.Combine(Path.GetTempPath(), "NovaStarProxy.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            Assert.Null(new UpdateState(folder).SkippedVersion);
            new UpdateState(folder).Skip(new Version(1, 2, 3));
            Assert.Equal(new Version(1, 2, 3), new UpdateState(folder).SkippedVersion);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\VCNS\\NovaStarProxy\\NovaStarProxy.exe\" --service", "C:\\Program Files\\VCNS\\NovaStarProxy\\NovaStarProxy.exe")]
    [InlineData("\"C:\\Program Files\\NovaStar Proxy\\NovaStarProxy.exe\" --service", "C:\\Program Files\\NovaStar Proxy\\NovaStarProxy.exe")]
    [InlineData("C:\\Tools\\NovaStarProxy.exe --service", "C:\\Tools\\NovaStarProxy.exe")]
    [InlineData("  \"C:\\A B\\x.exe\"", "C:\\A B\\x.exe")]
    public void Finds_the_program_in_a_service_command_line(string commandLine, string program)
    {
        Assert.Equal(program, SetupSteps.ProgramOf(commandLine));
    }

    [Fact]
    public void Paths_compare_regardless_of_case_and_trailing_slash()
    {
        Assert.True(Installation.SamePath(@"C:\Program Files\VCNS\NovaStarProxy", @"c:\program files\vcns\novastarproxy\"));
        Assert.False(Installation.SamePath(@"C:\Program Files\VCNS\NovaStarProxy", @"C:\Program Files\NovaStar Proxy"));
        Assert.False(Installation.SamePath(null, @"C:\"));
    }

    [Fact]
    public void Only_Program_Files_counts_as_protected()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        Assert.True(Installation.IsInProgramFiles(Path.Combine(programFiles, "VCNS", "NovaStarProxy", "NovaStarProxy.exe")));
        Assert.False(Installation.IsInProgramFiles(programFiles));
        Assert.False(Installation.IsInProgramFiles(programFiles + " Evil\\NovaStarProxy.exe"));
        Assert.False(Installation.IsInProgramFiles(Path.Combine(Path.GetTempPath(), "NovaStarProxy.exe")));
    }
}
