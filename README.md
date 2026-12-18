# NovaStar Proxy

A Windows system-tray application that gives NovaLCT a local virtual COM port. Everything written to that port is forwarded, byte for byte, to a remote NovaStar controller over TCP (for example a NovaPro UHD Jr on port 5200), and everything the controller sends back arrives on the COM port.

Nothing connects until you start a profile from the tray menu, and you can disconnect at any time without closing the application.

```
NovaLCT ──► COM9 ══ VCNS virtual COM driver ══ NovaStar Proxy ──► TCP ──► Controller :5200
```

The proxy never interprets NovaStar commands. It doesn't add, remove or reorder bytes, and it imposes no message boundaries.

> NovaStar Proxy is an independent tool by VCNS Tech Ltd. It is not affiliated with or endorsed by NovaStar; "NovaStar" and "NovaLCT" are used only to describe what it works with.

## Requirements

| Item | Notes |
| --- | --- |
| Windows 10 1809 or later, or Windows 11, 64-bit | Works with Secure Boot on; no test-signing mode. |
| `NovaStarProxy-<version>-setup.exe` | Installs it in `C:\Program Files\VCNS\NovaStarProxy`. The program is a single self-contained file: no .NET runtime needs installing. |

A normal application can't create a COM port by itself, so the proxy includes a virtual COM port driver: [**virtual-com**](https://github.com/vcns/virtual-com).
- It is a user-mode driver, so it doesn't depend on kernel-driver signing, including Windows 11's 2026 removal of trust for older cross-signed kernel drivers.
- The app installs the driver itself the first time it creates a port. That step asks for administrator approval.
- NovaStar's own USB VCP driver can't be used for this, because it creates a port only while a physical controller is plugged in.

> **Signing status:** until VCNS Tech Ltd's production code-signing certificate is in place, builds carry a test-signed driver. It installs only on PCs that trust the test certificate (see the installation guide).

com0com is still supported as a fallback; see the appendix of the installation guide.

## Installation

Step-by-step instructions, including checking the result, upgrading and uninstalling, are in **[docs/installation.md](docs/installation.md)**. In short:

1. **Download and run `NovaStarProxy-<version>-setup.exe`** from the [latest release](https://github.com/vcns/novastar-proxy/releases/latest). It installs NovaStar Proxy in `C:\Program Files\VCNS\NovaStarProxy`, starts it at sign-in, and offers to trust the driver's test certificate. An icon appears in the notification area.
2. **Add a profile.** Right-click the icon and choose **Settings → GUI**, then **Add**. Enter the controller's address and port (normally 5200).
   - The app chooses the local COM port: the next number above every COM port already used or reserved on the PC, including ports of unplugged devices.
3. **Save, then approve creating the virtual port** at the Windows prompt. This is the only step that needs admin rights.

Existing COM ports (for example COM3–COM5 may be used by existing MCTRL300 USB connections) are never opened, renamed or modified. Settings refuses any COM port that belongs to another device.

**Updates.** The installed program checks the [releases](https://github.com/vcns/novastar-proxy/releases) a minute after it starts and then daily. When there's a newer version it asks: **Install now**, **Later** or **Skip this version**. Installing needs administrator approval once; NovaStar Proxy then closes, ending any connection in progress, updates itself and the server-mode service, and starts again. Setup checks the download against the release's `SHA256SUMS.txt` before running it. To turn checking off, run Setup again and untick **Check for new versions**.

Upgrading from 1.1 or earlier: run Setup once. It moves NovaStar Proxy, and server mode if it's on, from `C:\Program Files\NovaStar Proxy` to the new folder. Each release carries just Setup and its checksum, `SHA256SUMS.txt`: the program, the driver and, for test builds, the driver's certificate are inside Setup. GitHub's own *Source code* downloads aren't needed to install. The installed `NovaStarProxy.exe` is a single self-contained file that also runs on its own from any folder, but a copy used that way doesn't update itself.

## Daily use

1. Pause Network Monitoring for the controller. Its TCP port accepts only one session at a time.
2. Right-click the tray icon and choose **Start → COM9 → 192.168.10.50:5200**. The app shows a reminder about Network Monitoring (you can turn this off in Settings).
3. When the icon turns green and the "COM9 connected" notification appears, open NovaLCT and use COM9.
4. When finished, right-click the icon and choose **COM9 — Connected → Disconnect**. Resume Network Monitoring.

How COM9 appears to NovaLCT:
- While the profile isn't connected, COM9 behaves like a serial port with nothing plugged in. CTS, DSR and DCD are low.
- Once the controller accepts the session, those lines rise.

Tray icon colours:

| Colour | Meaning |
| --- | --- |
| Grey | No active connections |
| Amber | Connecting, or disconnecting |
| Green | At least one profile connected |
| Red | The last connection attempt failed or dropped (cleared at the next start) |

The **Start** submenu shows each enabled profile's state (Stopped, Connected, "Last attempt: in use", and so on). Each active connection has its own menu entry showing:
- **Disconnect**;
- the connected time;
- whether NovaLCT has the port open and at what settings (e.g. "COM9 open at 115200 baud, 8N1");
- the bytes forwarded in each direction.

### What the error messages mean

| Message | Cause |
| --- | --- |
| **Port in use** | The controller accepted the connection and then closed it immediately, or before sending any data. It does this when another client, usually Network Monitoring, already holds its single session. The other client's session is not disturbed. Pause it and start again. |
| **Refused** | The host is reachable but nothing is listening on that TCP port. |
| **No response / timed out** | The host didn't answer within the connect timeout. Check the network, VPN or firewall. |
| **Unreachable / host not found** | There's no network route, or the host name doesn't resolve. |
| **Virtual port error** | The virtual port is missing or not running, or its proxy end is already in use by another program. |
| **Connection lost** | The link dropped mid-session. A dead link is detected within about 30 s, even when no data is flowing. |

Lost connections are never re-established automatically. Reconnecting is always your decision, so the proxy never competes with Network Monitoring for the session.

## Settings

| Setting | Default | Purpose |
| --- | --- | --- |
| Connect timeout | 5 s | How long to wait for the controller to accept the TCP connection. |
| Release interval | 2 s | After a session to a controller closes, how long to wait before connecting to it again, so the controller has time to release it. |
| In-use detection window | 1500 ms | If the controller closes a new connection within this time, the app reports **Port in use**. |
| Network Monitoring reminder | On | Shows the reminder to pause Network Monitoring before each connection. |
| Log forwarded data | Off | Writes every forwarded byte to the log in hex. Use it only for troubleshooting: the data can include controller configuration. |

Rules enforced when saving:

- Every profile needs a target server, a port (1–65535) and a COM port.
- Each COM port belongs to one profile, and each target server and port to one COM port.
- A connected profile can't be removed, and its connection fields can't be changed, until it is disconnected. Saving never interrupts an active connection.

**Proxy-side Port** is optional and normally blank. Fill it in only to use another virtual serial driver's port pair: enter the port at the other end of that pair.

### Labelling profiles for many customers

Each profile can also have a **Customer**, a **Label**, a **Device** (make and model) and **Notes**. For an integrator with dozens of customers:

- the tray's **Start** menu has a submenu per customer, with entries such as *COM9 · Main hall LED wall → 192.168.10.50:5200*;
- Settings has a **Filter** box and sortable column headings; **Add** copies the selected row's customer, and Customer and Device suggest earlier entries (Device also offers NovaStar's current range of 76 models);
- each virtual port is named after its customer and label in Device Manager, e.g. *Acme Ltd, Leeds – Main hall LED wall (COM9)*. Renaming an existing port asks for administrator approval;
- labels, devices and notes appear in notifications and the log, and can be edited while a profile is connected.

Shared ports in server mode have a **Label** too.

## Server mode: sharing USB controllers

Server mode works the other way round. It shares a management PC's own COM ports, such as MCTRL300s on USB, on TCP ports, so NovaStar Proxy on other PCs and Network Monitoring can reach them over the network:

```
NovaStar Proxy or Network Monitoring elsewhere ──► TCP 5203 ──► NovaStar Proxy server (service) ──► COM3 ──► MCTRL300
```

- Each shared port behaves like the UHD Jr on 5200: raw TCP, one client at a time, and any other client accepted and closed straight away, which NovaStar Proxy reports as **Port in use**.
- TCP ports are 5200 + the COM number: COM3 on **5203**, COM8 on **5208**.
- The COM port is opened only while a client is connected, with fixed serial settings (115200 8N1 by default).
- A Windows service, **NovaStar Proxy server**, does the work, so the ports stay available with nobody logged in. It runs as LocalService.
- Each port listens on one chosen address and serves only its **Allowed Clients**, with a firewall rule limited to them. Server mode is off until you turn it on.

To set it up, open **Settings → GUI → Server ports**. Tick **Share COM ports on the network**, add a row per COM port, list the allowed clients, and **Save**. Saving asks for administrator approval. The service runs the installed program in `C:\Program Files\VCNS\NovaStarProxy`, and updates restart it. A copy run without Setup from a folder standard users can change is copied to `C:\Program Files\NovaStar Proxy` for the service instead, because the service must run a file standard users can't replace. The test steps are in [Part 3 of the test guide](docs/testing.md#part-3-server-mode-sharing-the-mctrl300s).

## Files

| What | Where |
| --- | --- |
| Configuration (JSON) | `%APPDATA%\NovaStarProxy\config.json`. The previous version is kept as `config.json.bak`. A save replaces the file atomically, so a failed save never damages it. |
| Logs | `%LOCALAPPDATA%\NovaStarProxy\logs\novastar-proxy-YYYYMMDD.log`, kept for 30 days. Open it from **Settings → Open log file**. |
| Server mode settings | `%ProgramData%\NovaStarProxy\server.json`, changeable only by administrators. |
| Update check | `%LOCALAPPDATA%\NovaStarProxy\updates.json` (a skipped version) and `logs\updates.log`. Setup's settings are in `HKLM\SOFTWARE\VCNS\NovaStarProxy`. |
| Server mode log and status | `%ProgramData%\NovaStarProxy\service\logs\novastar-proxy-server-YYYYMMDD.log` and `status.json`. Open the log from the tray's **Server → Open server log folder**. |

The log records start and exit, every connection attempt with its target and COM port, the result and reason, NovaLCT's serial settings when the connection starts, and the bytes forwarded in each direction. The configuration contains no credentials.

## Security notes

- The proxy connects only to the endpoints you configure, and only when you start them.
- Unless server mode is on, it doesn't listen on any network port, accepts no remote commands, and doesn't change firewall settings.
- The installed program contacts `api.github.com` once a day to look for a newer release. Updates install only when someone chooses **Install now** and approves the administrator prompt, and only a Setup whose SHA-256 matches the release's `SHA256SUMS.txt` is run. Neither Setup nor the program is code-signed yet, so the checksum is only as trustworthy as the GitHub repository.
- With server mode on, each shared port listens on one address, for listed clients only, with a matching firewall rule. The service runs as LocalService, from Program Files, with settings only administrators can change.
- The TCP link to the controller is unencrypted, and NovaStar's protocol has no authentication, so anyone allowed to connect can drive the controller. Use a trusted network or VPN, and keep allowed clients tight.

## Building from source

NovaStar Proxy is the NovaStar edition of the **VCNS Virtual COM Bridge**, which lives in the [virtual-com](https://github.com/vcns/virtual-com) repository with the driver. This repository holds only what makes it NovaStar Proxy: the product name, NovaLCT wording, port 5200 as the default, the Network Monitoring reminder, and the documentation. Everything else, including the tray app, Settings window and the bridge itself, comes from the submodule.

Requirements:
- the .NET 10 SDK;
- [virtual-com](https://github.com/vcns/virtual-com), included as a git submodule;
- for a build that carries the driver: the virtual-com driver build tools (Visual Studio 2022 Build Tools with the C++ workload and Spectre-mitigated libraries, plus `nuget.exe`).

```powershell
git clone --recurse-submodules https://github.com/vcns/novastar-proxy.git
dotnet test NovaStarProxy.slnx                                # edition tests, plus the bridge's unit and loopback tests
dotnet publish src/NovaStarProxy -p:PublishProfile=win-x64    # -> artifacts\publish\win-x64\NovaStarProxy.exe
```

**Setup** is built with [Inno Setup](https://jrsoftware.org/isinfo.php) 6.3 or later from `installer\NovaStarProxy.iss`: `ISCC /DAppVersion=<version> /DPublishDir=<publish folder> [/DCertificate=<path>\vcom-test-signing.cer] installer\NovaStarProxy.iss`. It runs the program's own `--setup-prepare`, `--setup-finish` and `--setup-uninstall` steps, which close running copies and move the server-mode service, around copying the file. `scripts\Test-Setup.ps1` tests an upgrade, reinstall and uninstall end to end; it changes Program Files, a service and firewall rules, so run it only on a throwaway machine, as CI does.

**Including the driver.** The bridge embeds the virtual COM driver package when a *signed* package is present in `external\virtual-com\out\Release\package`. Build and sign it there by following the virtual-com README, or point `-p:VirtualComPackageDir=...` at another signed package. `scripts\Get-DriverPackage.ps1` downloads and checks the signed package from the virtual-com release the submodule is pinned to; then build with `-p:VirtualComPackageDir=artifacts\virtual-com\package\`, as CI does. Without a package, the app can still use existing ports and com0com, but it can't create VCNS ports itself.

**Releases.** GitHub Actions builds and tests every pull request and every push to `main`, with the driver from that virtual-com release installed on the runner, builds Setup and tests it with `scripts\Test-Setup.ps1`, and uploads the release files as a build artefact. A push to `main` whose `<Version>` in `src/NovaStarProxy/NovaStarProxy.csproj` has no `v<version>` tag yet also publishes that GitHub release, which installed copies then offer as an update. To release a change, raise the version in its pull request. The submodule must sit on a virtual-com release tag, so that the bridge and the driver come from the same release.

**Tests against a real port.** With a VCNS port installed, `$env:VCOM_TEST_PORT='COM20'; dotnet test NovaStarProxy.slnx` also runs the bridge's end-to-end tests through the real driver: a `System.IO.Ports` client, the bridge, TCP, and a fake controller.

Layout:

| Path | Contents |
| --- | --- |
| `src/NovaStarProxy` | The edition: `NovaStarEdition` (names, wording, defaults, Network Monitoring reminder) and `Main`; `Setup/` (Setup's steps) and `Updates/` (the update check) |
| `tests/NovaStarProxy.Tests` | Checks that the edition keeps version 1.0's folders, log names and defaults, and the update check's reading of releases |
| `installer/` | Setup's Inno Setup script |
| `external/virtual-com` | The driver, its .NET library, and the bridge engine and desktop app (submodule) |
| `docs/` | [Requirements specification](docs/requirements.md), [installation guide](docs/installation.md) and [test guide](docs/testing.md) |
| `gh-pages/` | The documentation website |

## Design notes and limitations

- The serial settings NovaLCT selects (baud rate, parity and so on) are stored by the driver and reported to the proxy, which shows them in the tray menu and logs them when a connection starts. They have no effect on the TCP link, which has no physical line settings.
- Session locking works across profiles in this application, matching both the configured name and the resolved address. Other applications such as Network Monitoring can only be detected through the controller's "in use" behaviour.

## Licence

[Microsoft Public License (MS-PL)](LICENSE), the same as the virtual-com driver it includes.
