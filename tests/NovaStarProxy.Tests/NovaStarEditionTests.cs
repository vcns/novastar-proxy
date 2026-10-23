namespace NovaStarProxy.Tests;

public sealed class NovaStarEditionTests
{
    private static readonly Vcns.VirtualCom.Bridge.BridgeEdition Edition = NovaStarEdition.Instance;

    [Fact]
    public void Keeps_the_folders_and_log_names_of_version_1_0()
    {
        // Changing these would leave existing users' profiles and logs behind, and let two copies run at once.
        Assert.Equal("NovaStarProxy", Edition.DataFolderName);
        Assert.Equal("novastar-proxy", Edition.LogFilePrefix);
    }

    [Fact]
    public void New_profiles_target_the_UHD_Jr_port()
    {
        Assert.Equal(5200, Edition.DefaultTargetPort);
    }

    [Fact]
    public void Shared_com_ports_are_numbered_from_the_UHD_Jr_port()
    {
        // COM3 is shared on 5203, so a Zabbix template for the UHD Jr only needs its port changed.
        Assert.Equal(5200, Edition.ServerPortBase);
    }

    [Fact]
    public void Zabbix_reminder_names_the_endpoint_and_port()
    {
        var reminder = Assert.IsType<Vcns.VirtualCom.Bridge.ConnectReminder>(Edition.ConnectReminder);
        Assert.Contains("{endpoint}", reminder.Text);
        Assert.Contains("{port}", reminder.Text);
        Assert.Contains("Zabbix", reminder.AfterDisconnect);
    }
}
