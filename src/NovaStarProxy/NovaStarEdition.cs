using Vcns.VirtualCom.Bridge;

namespace NovaStarProxy;

/// <summary>
/// The VCNS virtual COM bridge as NovaStar Proxy: NovaStar wording, port 5200, and the Network Monitoring reminder. In
/// server mode, MCTRL300s on COM3–COM8 are shared on TCP 5203–5208, next to the UHD Jr's 5200.
/// </summary>
internal static class NovaStarEdition
{
    public static BridgeEdition Instance { get; } = new()
    {
        ProductName = "NovaStar Proxy",
        // Unchanged since version 1.0, so existing profiles, settings and logs carry over.
        DataFolderName = "NovaStarProxy",
        LogFilePrefix = "novastar-proxy",
        SerialApplication = "NovaLCT",
        DeviceNoun = "controller",
        DefaultTargetPort = 5200,
        DeviceSuggestions = NovaStarModels.All,
        OtherClientExample = "Network Monitoring",
        ConnectReminder = new ConnectReminder(
            OptionLabel: "Remind me to pause Network Monitoring before connecting",
            Heading: "Pause Network Monitoring first",
            Text: "The controller at {endpoint} accepts only one TCP session at a time. Pause Network Monitoring for this controller "
                + "before connecting, and resume it after you disconnect {port}.\n\n"
                + "If Network Monitoring is still polling, the connection will be reported as \"in use\".",
            AfterDisconnect: "Remember to resume Network Monitoring."),
        ServerPortBase = 5200,
        AboutText = "NovaStar Proxy began as a way to let NovaLCT manage NovaStar LED controllers, such as a NovaPro UHD Jr on TCP port "
            + "5200, from anywhere on the network, without changing the controller or NovaLCT. Server mode then made USB-attached "
            + "controllers such as MCTRL300s reachable the same way. It's the NovaStar edition of the VCNS Virtual COM Bridge: the same "
            + "application with NovaStar wording, defaults, product suggestions and a reminder to pause Network Monitoring.\n\n"
            + "NovaStar Proxy is an independent tool from VCNS Tech Ltd. It isn't affiliated with or endorsed by NovaStar; NovaStar, "
            + "NovaLCT and NovaPro are trademarks of their owners.",
        Links =
        [
            new("NovaStar Proxy guide", "https://vcns.github.io/novastar-proxy/"),
            new("VCNS Virtual COM Bridge documentation", "https://vcns.github.io/virtual-com/bridge.html"),
            new("Source code and issues", "https://github.com/vcns/virtual-com"),
        ],
    };
}
