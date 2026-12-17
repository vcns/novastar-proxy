using System.Diagnostics;

namespace NovaStarProxy.Updates;

/// <summary>The update offer and its download, as one task dialog on the update check's own thread.</summary>
internal static class UpdateDialog
{
    private const string Caption = "NovaStar Proxy";

    /// <summary>Offers <paramref name="offer"/> and, if the user chooses to install it, downloads and verifies Setup.</summary>
    /// <returns>The verified Setup to run, or null if the user chose not to install, cancelled, or the download failed.</returns>
    public static string? Offer(UpdateOffer offer, Version current, UpdateState state, HttpClient http)
    {
        string? setup = null;
        var version = offer.Version.ToString(3);
        var install = new TaskDialogCommandLinkButton("Install now",
            "Windows asks for administrator approval. NovaStar Proxy then closes, ending any connection in progress, "
            + "updates itself and the server-mode service, and starts again.")
        { AllowCloseDialog = false };
        var later = new TaskDialogCommandLinkButton("Later", "Ask again tomorrow.");
        var skip = new TaskDialogCommandLinkButton("Skip this version", $"Don't offer {version} again.");
        var page = new TaskDialogPage
        {
            Caption = Caption,
            Heading = $"NovaStar Proxy {version} is available",
            Text = $"This PC has version {current.ToString(3)}. <a href=\"notes\">What's new in {version}</a>",
            EnableLinks = true,
            Icon = TaskDialogIcon.Information,
            AllowCancel = true,
            Buttons = { install, later, skip },
        };
        page.LinkClicked += (_, _) => OpenInBrowser(offer.ReleasePage);
        install.Click += (_, _) => page.Navigate(DownloadPage(offer, state, http, path => setup = path));

        if (TaskDialog.ShowDialog(page, TaskDialogStartupLocation.CenterScreen) == skip)
            state.Skip(offer.Version);
        return setup;
    }

    public static void ShowNotInstalled(UpdateOffer offer, string reason, string? setupLog)
    {
        var page = new TaskDialogPage
        {
            Caption = Caption,
            Heading = $"NovaStar Proxy {offer.Version.ToString(3)} wasn't installed",
            Text = reason + " If Windows asked for administrator approval, it may have been declined. NovaStar Proxy "
                + "offers the update again tomorrow, or download Setup from the <a href=\"release\">release page</a>.",
            EnableLinks = true,
            Icon = TaskDialogIcon.Warning,
            Buttons = { TaskDialogButton.OK },
            Footnote = setupLog is null ? null : new TaskDialogFootnote($"Setup's log: {setupLog}"),
        };
        page.LinkClicked += (_, _) => OpenInBrowser(offer.ReleasePage);
        TaskDialog.ShowDialog(page, TaskDialogStartupLocation.CenterScreen);
    }

    private static TaskDialogPage DownloadPage(UpdateOffer offer, UpdateState state, HttpClient http, Action<string> downloaded)
    {
        var progress = new TaskDialogProgressBar(TaskDialogProgressBarState.Marquee);
        var page = new TaskDialogPage
        {
            Caption = Caption,
            Heading = $"Downloading NovaStar Proxy {offer.Version.ToString(3)}",
            Text = "Connecting to GitHub…",
            ProgressBar = progress,
            AllowCancel = true,
            Buttons = { TaskDialogButton.Cancel },
        };

        var cancel = new CancellationTokenSource();
        // A WinForms timer runs on this thread, which the task dialog's message loop serves, so it can update the page.
        var timer = new System.Windows.Forms.Timer { Interval = 200 };
        page.Destroyed += (_, _) =>
        {
            timer.Dispose();
            cancel.Cancel();
        };
        page.Created += (_, _) =>
        {
            var download = new UpdateDownload(offer, http);
            var task = Task.Run(() => download.RunAsync(cancel.Token));
            timer.Tick += (_, _) =>
            {
                var (received, total) = download.Progress;
                if (total > 0)
                {
                    progress.State = TaskDialogProgressBarState.Normal;
                    progress.Value = (int)Math.Clamp(received * 100 / total, 0, 100);
                    page.Text = $"{received / 1048576.0:0.0} MB of {total / 1048576.0:0.0} MB";
                }
                if (!task.IsCompleted)
                    return;
                timer.Stop();
                if (task.IsCompletedSuccessfully)
                {
                    state.Log($"Downloaded and verified {task.Result}.");
                    downloaded(task.Result);
                    page.BoundDialog?.Close();
                }
                else if (!cancel.IsCancellationRequested)
                {
                    var error = task.Exception?.GetBaseException().Message ?? "The download failed.";
                    state.Log($"Downloading version {offer.Version} failed: {error}");
                    page.Navigate(new TaskDialogPage
                    {
                        Caption = Caption,
                        Heading = "The update couldn't be downloaded",
                        Text = error + " NovaStar Proxy offers it again tomorrow.",
                        Icon = TaskDialogIcon.Warning,
                        Buttons = { TaskDialogButton.OK },
                    });
                }
            };
            timer.Start();
        };
        return page;
    }

    private static void OpenInBrowser(Uri url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // No browser: nothing else to do.
        }
    }
}
