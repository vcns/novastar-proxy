using Vcns.VirtualCom.Desktop;

namespace NovaStarProxy;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args) => BridgeApp.Run(NovaStarEdition.Instance, args);
}
