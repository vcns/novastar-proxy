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
| Server mode: bytes unchanged both ways; a second client accepted then closed without disturbing the first; clients outside the allow-list closed; the COM port open only while a client is connected | `PortServerTests` |
| Server mode: a missing device closes the client and the port keeps listening; a busy TCP port is reported; only changed ports restart | `PortServerTests` |
| Client mode against server mode: bytes end to end, and "in use" when the shared port is busy | `PortServerTests.Client_mode_…` |
| Server mode through the real driver: the configured baud rate and format reach the COM port | `ServerEndToEndTests` (with `VCOM_TEST_PORT`) |
| Server settings: validation, allow-list parsing, TCP port suggestion (5200 + COM number), file round trip | `ServerConfigTests` |
| Update check: only a published release tagged v*x.y.z* with its own Setup and `SHA256SUMS.txt`, downloaded from github.com, is offered; version comparison; reading checksums; a skipped version is remembered | `UpdateTests` |
| Setup, on CI's throwaway machine: upgrading a copy installed the 1.1 way with server mode on (the service and firewall rules move to the installed program and it shares its port again; the old copy and its Startup shortcut are removed; the test certificate is trusted and left beside the program; the running tray program is closed and started again), reinstalling with options unticked, and uninstalling (service, firewall rules, program, shortcuts and registry values removed) | `scripts/Test-Setup.ps1` |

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
4. Pause Network Monitoring for the UHD Jr.
5. Start the profile from the tray, and wait for the green icon and the "connected" notification.
6. In NovaLCT, select COM9 and run controller discovery and **read-only** operations: read the receiving-card or screen configuration, and read the version information.
7. Disconnect from the tray, then resume Network Monitoring.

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

1. With Network Monitoring polling (or another client connected to port 5200), start the profile.
2. Confirm the app reports **Port in use**.
3. Confirm Network Monitoring keeps polling without errors caused by the attempt.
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

1. On a clean Windows 10 or 11 x64 machine, run Setup with its options as they are, then create a port. There is no separate driver to install.
2. Confirm it runs without installing .NET, and that NovaStar Proxy is in `C:\Program Files\VCNS\NovaStarProxy` and listed in **Settings → Apps → Installed apps**.
3. Confirm creating a port asks for administrator approval, and that everything else (start, stop, settings) works as a standard user.

Setup and updates on the management host are in [Part 4](#part-4-setup-and-updates).

### 12. Labels for many customers

1. Give three profiles a Customer (two the same), Label, Device and Notes, and save. Creating their ports should name them in Device Manager, e.g. "Acme Ltd, Leeds – Main hall LED wall (COM9)". This step runs with administrator rights and hasn't yet been tried on real hardware.
2. Change one label and save. Expect the offer "Update the names shown in Device Manager?"; accept it and check the new name. Clear both Customer and Label on one profile and save: its port should go back to "VCNS Virtual COM Port (COMn)".
3. In the tray, **Start** should have a submenu per customer, entries showing the label, and tool tips showing device and notes.
4. In Settings, type part of a customer name in **Filter**: only matching rows show, with "Showing n of m". Click the Customer heading to sort.
5. With a profile connected, change its label and save. It stays connected, and its tray entry shows the new label.
6. Check NovaLCT's COM port list still shows the port (whether NovaLCT shows names or only numbers).

### 13. Settings tabs and About

1. Open **Settings → GUI**. **Client profiles** and **Server ports** each start with a diagram (NovaLCT → NovaStar Proxy → controller on TCP 5200; clients → NovaStar Proxy service → controller on COM3). Check the labels aren't cut off, including at 125% or 150% display scaling.
2. On **About**, check the version matches the .exe, the text scrolls, and each link opens in the browser. The NovaStar Proxy guide link stays a 404 until the repository is public.

## Part 3: Server mode (sharing the MCTRL300s)

Server mode shares the management host's COM3–COM8 on TCP ports 5203–5208, behaving like the UHD Jr on 5200. Run these steps on the **management host**, with a second PC (the workstation) as the client. The elevated steps (service, firewall, folder permissions) haven't been run on real hardware yet, so note anything that differs.

**Before you start.** Close NovaLCT on the host, and check nothing else there opens COM3–COM8 directly: a COM port can only be open in one program at a time. Find the MCTRL300's serial settings (normally the ones NovaLCT uses over USB); the default is 115200 8N1.

### 1. Share one port

1. Start NovaStar Proxy as installed by Setup or, for a copy used without Setup, `NovaStarProxy.exe` 1.1.1 or later from any folder. Running it as administrator isn't needed.
2. **Settings → GUI → Server ports**. Tick **Share COM ports on the network**.
3. Choose **Add**. Expect **COM3**, TCP **5203**, the host's main address under **Listen On**, and its subnet under **Allowed Clients**. Narrow Allowed Clients to the workstation's address, and add the Network Monitoring server's (or proxy's) address if it will poll.
4. Set Baud, Format and Flow Control to the MCTRL300's settings, then **Save** and approve the Windows prompt.
5. **Pass:** "Server settings applied". If you started a copy outside Program Files, the details say it copied the program to `C:\Program Files\NovaStar Proxy` for the service, and that folder holds `NovaStarProxy.exe` and `service-copy.txt`. The row's Status says **Listening**, and the tray's **Server** entry lists COM3 on TCP 5203.

Check what it changed:

```powershell
Get-Service NovaStarProxyServer | Format-List Name, DisplayName, Status, StartType
Get-CimInstance Win32_Service -Filter "Name='NovaStarProxyServer'" | Select-Object StartName, PathName   # expect NT AUTHORITY\LocalService
Get-NetFirewallRule -DisplayName 'NovaStar Proxy server' | Get-NetFirewallAddressFilter                    # expect your allowed clients
Get-NetTCPConnection -State Listen -LocalPort 5203
(Get-Acl "$env:ProgramData\NovaStarProxy").Access | Format-Table IdentityReference, FileSystemRights        # Users: read only
```

### 2. Connect from the workstation

1. On the workstation: `Test-NetConnection <host> -Port 5203` should succeed.
2. In NovaStar Proxy on the workstation, add a profile: Target Server = the host, Target Port = **5203**. Create its port (e.g. COM9) and start it.
3. In NovaLCT on the workstation, select COM9 and run **read-only** operations against the MCTRL300.
4. **Pass:** NovaLCT reads the MCTRL300 as it would over USB. The host's Server status shows the workstation connected.

### 3. Single session

1. While the workstation is connected, run `Test-NetConnection <host> -Port 5203` from a third machine, or start a second profile to the same port elsewhere.
2. **Pass:** the second client is closed straight away (NovaStar Proxy reports **Port in use**), the workstation's session carries on, and the host's tray shows "Turned away …".

### 4. Device and network failures

- **Unplug the MCTRL300's USB** while connected. Expect the workstation's session to end. The host's status shows "COM3 isn't present" for the next attempt. Plug it back in and connect again.
- **Restart the host without logging in.** From the workstation, connecting to 5203 should work: the service starts on its own.
- **Port clash:** set a row's TCP Port to one something else listens on. Expect "Not listening: TCP port … is already in use".

### 5. Network Monitoring

1. Copy the UHD Jr's Network Monitoring template or check for the MCTRL300, changing only the host and port (5203). Some checks may need adjusting if the MCTRL300 answers differently from the UHD Jr.
2. **Pass:** Network Monitoring polls the MCTRL300 through 5203, and NovaStar Proxy on the workstation reports **Port in use** while a poll is connected, as it does for the UHD Jr.

### 6. Switching off

1. Untick **Share COM ports on the network**, save and approve.
2. **Pass:** `Get-Service NovaStarProxyServer` reports it doesn't exist, the firewall rule is gone, nothing listens on 5203, and COM3 works with NovaLCT on the host again. If step 1 copied the program, `C:\Program Files\NovaStar Proxy` is gone too.

## Part 4: Setup and updates

Setup's upgrade from a 1.1-style copy, reinstalling and uninstalling are tested automatically on every build (`scripts/Test-Setup.ps1`), but on a VM with no NovaLCT, no real controllers and nobody signed in. These steps check the same on the management host, and the update offer, which only a newer release can show.

### 1. Upgrade the management host from 1.1

1. On the management host, with 1.1 running and server mode sharing COM3, run the latest release's Setup, `NovaStarProxy-<version>-setup.exe`, and keep its options.
2. **Pass:** NovaStar Proxy closes and starts again from `C:\Program Files\VCNS\NovaStarProxy`, and **Settings → About** shows that version. `C:\Program Files\NovaStar Proxy` is gone, and so is any Startup shortcut to it.
3. **Pass:** server mode still shares COM3 on 5203: the workstation connects as in Part 3, step 2. The service now runs the installed program:

```powershell
(Get-CimInstance Win32_Service -Filter "Name='NovaStarProxyServer'").PathName
Get-NetFirewallRule -DisplayName 'NovaStar Proxy server' | Get-NetFirewallApplicationFilter | Select-Object Program
```

### 2. The update offer

This needs a release newer than the installed one, so do it when the next release is published.

1. Sign in to a PC with the older version installed by Setup. Within a minute of NovaStar Proxy starting, or a day after its last check, it offers the new version.
2. **What's new** opens the release page. **Later** closes the offer until the next day.
3. With a profile connected, choose **Install now**. The download shows its progress, then Windows asks for approval.
4. **Pass:** the connection ends, NovaStar Proxy closes and starts again at the new version, and server mode, if it's on, is listening again. `%LOCALAPPDATA%\NovaStarProxy\logs\updates.log` records the offer, the verified download and Setup starting.
5. On another PC, choose **Skip this version**. **Pass:** it isn't offered again after restarting NovaStar Proxy, but the next version is.

### 3. Uninstall

1. Remove the profiles and their virtual ports from Settings, then uninstall NovaStar Proxy from **Settings → Apps → Installed apps**.
2. **Pass:** NovaStar Proxy closes; `C:\Program Files\VCNS\NovaStarProxy`, its shortcuts and `HKLM\SOFTWARE\VCNS\NovaStarProxy` are gone; and if server mode was on, the service and its firewall rules are gone too. `%APPDATA%\NovaStarProxy` and `%ProgramData%\NovaStarProxy` are kept.
