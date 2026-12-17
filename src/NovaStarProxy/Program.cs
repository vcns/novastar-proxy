using NovaStarProxy.Setup;
using NovaStarProxy.Updates;
using Vcns.VirtualCom.Desktop;

namespace NovaStarProxy;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var edition = NovaStarEdition.Instance;
        // Setup's own steps, run with administrator rights around installing or removing the program file.
        if (SetupSteps.TryRun(args, edition, out var exitCode))
            return exitCode;

        // The tray program itself, not the service or the elevated port helper, which the bridge starts with arguments.
        if (args.Length == 0)
            Updater.Start(edition.DataFolderName);
        return BridgeApp.Run(edition, args);
    }
}
