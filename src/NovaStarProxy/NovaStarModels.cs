namespace NovaStarProxy;

/// <summary>
/// NovaStar's current products, offered as suggestions in Settings' Device column. Taken from the product pages at
/// novastar.tech (LED Control System, Processors, Nova Cloud and Accessories) in October 2026. Passive accessories
/// (sensors, splitters) and software are left out, as are discontinued models; anything already typed in the column is
/// suggested as well, so older models still complete once used.
/// </summary>
internal static class NovaStarModels
{
    public static IReadOnlyList<string> All { get; } =
    [
        // Video controllers
        "NovaPro UHD Jr",
        "VX400 Pro",
        "VX600 Pro",
        "VX1000 Pro",
        "VX2000 Pro",

        // Video splicing, video and control processors, media servers
        "H2",
        "H5",
        "H9",
        "H15",
        "H20",
        "HDR Master 4K",
        "Vunit 3000",
        "Kompass FX3 Pro",
        "ET1S-G",
        "ET2S-G",
        "ET4S-G",
        "ET16S-G",

        // AV over IP (MG series)
        "MG200",
        "MG201",
        "MG420",
        "MG421",
        "MGT600",
        "MGT1000",
        "MGT2000",

        // COEX controllers
        "MX6000 Pro",
        "MX2000 Pro",
        "MX40 Pro",
        "MX30",
        "MX20",
        "KU20",
        "CX40 Pro",

        // Independent controllers and sending cards
        "MCTRL R5",
        "MCTRL4K",
        "MCTRL700",
        "MCTRL600",
        "MCTRL660",
        "MCTRL660 PRO",
        "MCTRL300",
        "MSD300",

        // Playback control processors, multimedia players, LED and LCD control boxes
        "TU15 Pro",
        "TU20 Pro",
        "TU4K Pro",
        "TB10 Plus",
        "TB20 Plus",
        "TB30",
        "TB50",
        "TB60",
        "MBOX600 Pro",
        "LCB2K",
        "LCB4K",

        // Receiving cards
        "XA50 Pro",
        "A5s Plus",
        "A7s Plus",
        "A8s-N",
        "A10s Plus-N",
        "A10s Pro",
        "MRV208-1",
        "MRV412-N",
        "MRV416-N",
        "MRV532",
        "MRV570-1",
        "BR203-N",
        "BR840",
        "BR840 Pro",
        "BR860",
        "BR860 Pro",

        // Fibre converters, multifunction and monitoring cards
        "CVT10-S",
        "CVT10-M",
        "CVT10 Pro-S",
        "CVT10 Pro-M",
        "CVT310",
        "CVT320",
        "CVT4K-S",
        "MFN300",
        "MFN300-B",
        "MON300",
    ];
}
