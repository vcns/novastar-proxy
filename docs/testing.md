# Test guide

The automated tests (`dotnet test NovaStarProxy.slnx`, which includes the bridge's tests from the virtual-com submodule) cover configuration, port allocation and the bridge itself, using a simulated controller and a simulated serial port over loopback. When a VCNS virtual port is installed and `VCOM_TEST_PORT` is set, they also run an end-to-end test through the real driver: a `System.IO.Ports` client, the proxy, TCP and a fake controller. What they can't cover is NovaLCT itself and the UHD Jr. Those need the steps below, on the NovaStar management workstation.

Run [Part 1](#part-1-proof-of-concept) before anything else. It answers the project's biggest open question: does NovaLCT work unchanged through the virtual COM driver and the bridge?

## What the automated tests already cover

| Area | Covered by |
| --- | --- |
| Bytes unchanged in both directions: 1 MB and 750 KB of random data in random fragment sizes, sent simultaneously | `ProxySessionTests.Bytes_are_forwarded_unchanged_in_both_directions` |
| A second client is reported as "in use" without disturbing the first | `Concurrent_session_is_reported_as_in_use_without_disturbing_the_existing_one` |
| Refused, unreachable and unknown host; cancelling a slow connect | `Refused_connection_is_reported`, `Unreachable_host_…`, `Unknown_host_is_reported`, `Start_can_be_cancelled_while_connecting` |
| Remote close, connection reset, and release of the virtual port afterwards | `Remote_disconnect_after_data_…`, `Connection_reset_mid_session_is_reported_as_lost` |
| Session lock by name and by resolved address; release interval before reconnecting | `Same_endpoint_cannot_be_started_twice`, `Same_controller_under_another_name_…`, `Restart_waits_for_the_release_interval_…` |
| Exit closes every socket and port | `Stop_all_releases_every_session` |
| Validation rules, rejection of COM ports owned by other devices, and "next number above everything in use" allocation | `ConfigValidatorTests`, `PortInventoryTests` |
| Atomic save; a failed or invalid save leaves the previous file intact | `ConfigStoreTests` |

## Useful commands

All are run in PowerShell. Replace the address with your controller's.

```powershell
# TCP connections to the controller (expect none until you start a profile)
Get-NetTCPConnection -RemoteAddress 192.168.10.50 -RemotePort 5200 -ErrorAction SilentlyContinue

# COM ports Windows currently knows about
Get-ItemProperty HKLM:\HARDWARE\DEVICEMAP\SERIALCOMM

# Virtual COM ports and their state
Get-PnpDevice -Class Ports | Where-Object InstanceId -like 'ROOT\VCNSVCOM*' | Format-Table Status, FriendlyName
```

The log is under **Settings → Open log file**.

## Part 1: Proof of concept

1. Install NovaStar Proxy and create the first virtual port by following the [installation guide](installation.md), including its check that the port is running.
2. Before installing anything, note the existing COM ports (Device Manager, *Ports (COM & LPT)*). Expect COM3–COM8 for the MCTRL300s.
3. Add one profile for the UHD Jr, save, and approve creating the virtual port. The suggested number should be above every existing port, e.g. **COM9**.
4. Pause Zabbix polling for the UHD Jr.
5. Start the profile from the tray, and wait for the green icon and the "connected" notification.
6. In NovaLCT, select COM9 and run controller discovery and **read-only** operations: read the receiving-card or screen configuration, and read the version information.
7. Disconnect from the tray, then resume Zabbix.

**Pass:** NovaLCT finds the controller and the reads succeed. Record what NovaLCT showed and keep the log file.

If NovaLCT can't open or find COM9, or discovery fails:

- Check whether COM9 appears in NovaLCT's port list at all.
- Check whether the log shows bytes forwarded in both directions.
- Repeat with **Log forwarded data** switched on for a single attempt, and keep the log. This shows whether NovaLCT sent anything and whether the controller replied. Turn the option off afterwards.

## Part 2: Acceptance checklist

The numbering follows section 8 of the [requirements specification](requirements.md).

### 1. Configuration management

1. Add three profiles, one of them disabled. Edit a target address and save.
2. Try invalid input and confirm each is rejected with a clear message: an empty server, port `70000`, the same COM port twice, the same server and port twice, and COM3.
3. Remove a profile and save. Accept the offer to remove its unused virtual port.
4. Exit and restart the app, and confirm the profiles are unchanged. Restart Windows and confirm again.
5. Confirm the disabled profile doesn't appear under **Start**.
6. Close Settings with unsaved changes and confirm the app asks whether to save or discard them.

### 2. One-to-one mapping

1. Configure two profiles for two different controllers (or one controller and one closed port), on COM9 and COM10.
2. Start both. Use `Get-NetTCPConnection` to confirm each connects only to its own endpoint, and check that the log lines name the right COM port and target.

### 3. COM port preservation

1. Before and after creating virtual ports, compare Device Manager and the `SERIALCOMM` output.
2. Confirm COM3–COM8 are unchanged and still work with NovaLCT over USB.
3. In Settings, try to assign COM3 to a profile. It must be refused as belonging to another device.

### 4. On-demand connection

1. Start the app.
2. Confirm `Get-NetTCPConnection` shows no connection to any controller until you choose **Start**.

### 5. Bidirectional forwarding

Covered byte-for-byte by the automated test. On the workstation, the NovaLCT read operations in Part 1 exercise both directions. The byte counters in the tray menu and the log should both increase.

### 6. NovaLCT compatibility

This is Part 1.

### 7. Session exclusivity

1. With Zabbix polling running (or another client connected to port 5200), start the profile.
2. Confirm the app reports **Port in use**.
3. Confirm Zabbix keeps polling without errors caused by the attempt.
4. Try starting two profiles that point at the same controller. The second must be refused.

### 8. Disconnect and reconnect

1. Start, then disconnect. Confirm the TCP connection disappears from `Get-NetTCPConnection` (allow a few seconds).
2. Start again. The status may briefly show "Waiting … for the controller to release the previous session", and then it connects.

### 9. Failure handling

For each case below, keep the tray menu and Settings open and confirm they stay responsive.

- **Unreachable host:** profile pointing at an unused address on the controller's subnet. Expect a "No response" message.
- **Refused connection:** correct address, wrong port (e.g. 5201). Expect "refused".
- **Remote disconnect:** power-cycle the controller or restart its network while connected. Expect a "disconnected" notification with the reason.
- **Interrupted network:** unplug the workstation's network cable while connected and idle. Within about 30 s, expect "Connection lost". Reconnect the cable and start again.

### 10. Application exit

1. While connected, choose **Exit**.
2. Confirm the process ends, the TCP connection is gone, and COM9 can be opened by another program (or by the app after a restart).

### 11. Deployment

1. On a clean Windows 10 or 11 x64 machine, copy the .exe and create a port. There is no separate driver to install.
2. Confirm it runs without installing .NET.
3. Confirm creating a port asks for administrator approval, and that everything else (start, stop, settings) works as a standard user.
