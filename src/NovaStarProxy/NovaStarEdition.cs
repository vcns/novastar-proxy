using Vcns.VirtualCom.Bridge;

namespace NovaStarProxy;

/// <summary>
/// The VCNS virtual COM bridge as NovaStar Proxy: NovaStar wording, port 5200, and the Zabbix reminder. In server mode,
/// MCTRL300s on COM3–COM8 are shared on TCP 5203–5208, next to the UHD Jr's 5200.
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
        DeviceSuggestions = ["NovaPro UHD Jr", "MCTRL300"],
        OtherClientExample = "Zabbix polling",
        ConnectReminder = new ConnectReminder(
            OptionLabel: "Remind me to pause Zabbix polling before connecting",
            Heading: "Pause Zabbix polling first",
            Text: "The controller at {endpoint} accepts only one TCP session at a time. Pause Zabbix polling for this controller "
                + "before connecting, and resume it after you disconnect {port}.\n\n"
                + "If Zabbix is still polling, the connection will be reported as \"in use\".",
            AfterDisconnect: "Remember to resume Zabbix polling."),
        ServerPortBase = 5200,
    };
}
