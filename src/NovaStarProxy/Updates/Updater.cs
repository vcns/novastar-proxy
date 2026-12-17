using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using NovaStarProxy.Setup;

namespace NovaStarProxy.Updates;

/// <summary>
/// Checks GitHub for a newer release a minute after the program starts and then once a day, and offers to install it.
/// Only the copy Setup installed checks, and only while Setup's "Check for new versions" option is on. Installing runs
/// the new Setup silently: Windows asks for administrator approval, then Setup closes this program, updates it,
/// restarts the server-mode service and starts the program again.
/// </summary>
internal static class Updater
{
    private static readonly TimeSpan FirstCheck = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);

    private static readonly HttpClient Http = CreateClient();

    public static void Start(string dataFolderName)
    {
        if (!Installation.ChecksForUpdates())
            return;
        var state = new UpdateState(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), dataFolderName));
        // Its own STA thread, so the offer is a window of its own and never waits for, or blocks, the tray menu. It
        // shows one offer at a time, and the program exits without waiting for it.
        var thread = new Thread(() => Run(state)) { IsBackground = true, Name = "Update check" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public static Version CurrentVersion => ReleaseFeed.Normalise(typeof(Updater).Assembly.GetName().Version ?? new Version());

    private static void Run(UpdateState state)
    {
        Thread.Sleep(FirstCheck);
        while (true)
        {
            try
            {
                CheckOnce(state);
            }
            catch (Exception ex)
            {
                state.Log($"Update check failed: {ex.Message}");
            }
            Thread.Sleep(CheckInterval);
        }
    }

    private static void CheckOnce(UpdateState state)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var request = new HttpRequestMessage(HttpMethod.Get, ReleaseFeed.LatestRelease);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var response = Http.Send(request, timeout.Token);
        response.EnsureSuccessStatusCode();
        using var reader = new StreamReader(response.Content.ReadAsStream(timeout.Token));
        var offer = ReleaseFeed.Parse(reader.ReadToEnd());

        var current = CurrentVersion;
        if (offer is null || offer.Version <= current || offer.Version == state.SkippedVersion)
            return;
        state.Log($"Version {offer.Version} is available; this is {current}.");
        var setup = UpdateDialog.Offer(offer, current, state, Http);
        if (setup is not null)
            Install(setup, offer, state);
    }

    /// <summary>
    /// Starts the downloaded Setup. Setup asks for administrator approval itself, which lets it start the updated
    /// program as this user afterwards. When it succeeds it closes this program, so returning here means it didn't.
    /// </summary>
    private static void Install(string setup, UpdateOffer offer, UpdateState state)
    {
        var log = Path.Combine(Path.GetDirectoryName(setup)!, "setup.log");
        state.Log($"Starting Setup for version {offer.Version}: {setup}");
        int exitCode;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(setup, $"/SILENT /SUPPRESSMSGBOXES /NORESTART /LOG=\"{log}\"")
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(setup),
            }) ?? throw new InvalidOperationException("Setup didn't start.");
            process.WaitForExit();
            exitCode = process.ExitCode;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            state.Log($"Setup couldn't be started: {ex.Message}");
            UpdateDialog.ShowNotInstalled(offer, ex.Message, null);
            return;
        }
        state.Log($"Setup ended with exit code {exitCode} without updating this program.");
        UpdateDialog.ShowNotInstalled(offer, $"Setup ended with exit code {exitCode}.", File.Exists(log) ? log : null);
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("NovaStarProxy", CurrentVersion.ToString(3)));
        return client;
    }
}

/// <summary>Downloads Setup and checks it against the release's SHA256SUMS.txt before anything runs it.</summary>
internal sealed class UpdateDownload(UpdateOffer offer, HttpClient http)
{
    private long _received;
    private long _total;

    public (long Received, long Total) Progress => (Interlocked.Read(ref _received), Interlocked.Read(ref _total));

    /// <returns>The path of the verified Setup, in a new folder under %TEMP%.</returns>
    public async Task<string> RunAsync(CancellationToken cancel)
    {
        var checksums = await http.GetStringAsync(offer.ChecksumsUrl, cancel);
        var expected = ReleaseFeed.Sha256Of(checksums, offer.SetupName)
            ?? throw new InvalidDataException($"The release's {ReleaseFeed.ChecksumsName} doesn't list {offer.SetupName}.");

        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "NovaStarProxy-update", Guid.NewGuid().ToString("N")));
        var path = Path.Combine(folder.FullName, offer.SetupName);
        string actual;
        using (var response = await http.GetAsync(offer.SetupUrl, HttpCompletionOption.ResponseHeadersRead, cancel))
        {
            response.EnsureSuccessStatusCode();
            Interlocked.Exchange(ref _total, response.Content.Headers.ContentLength ?? 0);
            await using var source = await response.Content.ReadAsStreamAsync(cancel);
            await using var target = File.Create(path);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[81920];
            int read;
            while ((read = await source.ReadAsync(buffer, cancel)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                await target.WriteAsync(buffer.AsMemory(0, read), cancel);
                Interlocked.Add(ref _received, read);
            }
            actual = Convert.ToHexStringLower(hash.GetHashAndReset());
        }

        if (actual != expected)
        {
            File.Delete(path);
            throw new InvalidDataException("The download doesn't match the release's checksum, so it wasn't run. Try again later.");
        }
        return path;
    }
}
