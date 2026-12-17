# Installing NovaStar Proxy

NovaStar Proxy includes its own virtual COM port driver, the [VCNS virtual COM driver](https://github.com/vcns/virtual-com). It is a user-mode driver, so it works on Windows 10 and 11 with Secure Boot on, needs no test-signing mode, and is unaffected by Windows 11's 2026 removal of trust for older kernel drivers. There is nothing else to install. Creating or removing a virtual port asks for administrator approval once each time; everything else runs as a normal user.

Allow about 10 minutes. Then do the proof-of-concept test in [testing.md](testing.md#part-1-proof-of-concept).

> **Until VCNS Tech Ltd's production signing certificate is in place**, builds carry a driver signed with a *test* certificate. Windows installs it only on PCs that trust that certificate. Section 2 covers this temporary step.

## Requirements

- Windows 10 version 1809 or later, or Windows 11, 64-bit.
- An account that can approve administrator prompts, for creating ports.

## 1. Install the program

1. Download `NovaStarProxy-<version>-win-x64.zip` from the [latest release](https://github.com/vcns/novastar-proxy/releases/latest) and unzip it. It holds `NovaStarProxy.exe` and, while the driver is test-signed, `vcom-test-signing.cer` for section 2.
2. Create `C:\Program Files\NovaStar Proxy` and copy **`NovaStarProxy.exe`** into it. Copying into Program Files needs administrator approval; normal users then can't modify the file.
3. Right-click the .exe, choose **Properties**, and tick **Unblock** if it's there.
4. Double-click it to start it. Until the program itself is code-signed, SmartScreen may warn the first time: choose **More info → Run anyway**.
5. A connector icon appears in the notification area. If you don't see it, click the **^** arrow by the clock. To keep it visible, go to Settings → Personalisation → Taskbar → Other system tray icons and turn on NovaStar Proxy.
6. Optional: to start it at logon, press **Win + R**, type `shell:startup`, and put a shortcut to the .exe in the folder that opens.

## 2. Test builds only: trust the test certificate

Skip this section for production-signed builds.

You'll need the file `vcom-test-signing.cer` from the release zip, or the one that came with your test build. In an **administrator** PowerShell, run:

```powershell
Import-Certificate -FilePath .\vcom-test-signing.cer -CertStoreLocation Cert:\LocalMachine\Root
Import-Certificate -FilePath .\vcom-test-signing.cer -CertStoreLocation Cert:\LocalMachine\TrustedPublisher
```

This tells Windows to trust software signed with that certificate on this PC. Remove the trust when testing is over:

```powershell
Get-ChildItem Cert:\LocalMachine\Root, Cert:\LocalMachine\TrustedPublisher |
    Where-Object Subject -like 'CN=VCNS Virtual COM*' | Remove-Item
```

## 3. Create the first virtual port

1. Right-click the tray icon and choose **Settings → GUI**. The line near the top should mention **VCNS virtual COM (included)**.
2. Choose **Add** and fill in the row:
   - **Target Server:** the controller's IP address or host name.
   - **Target Port:** leave it at 5200.
   - **Local COM Port:** leave the suggestion. It is the next number above every COM port already used or reserved on this PC, e.g. COM9.
3. Choose **Save**. When asked **"Create virtual port COM9?"**, choose **Create**, then **Yes** at the Windows prompt. The first time, this also installs the driver.
4. Wait for **"Virtual ports ready"**. The row's *Virtual Port* column should say **"Virtual port ready (VCNS virtual COM driver)"**.

Then check:

- **Device Manager → Ports (COM & LPT):** COM9 should be listed with no warning icon. It's named after the profile's customer and label, e.g. **Acme Ltd, Leeds – Main hall LED wall (COM9)**, or **VCNS Virtual COM Port (COM9)** if the profile has neither.
- **The same list:** COM3–COM8 should be exactly as before.

Each further controller gets its own profile. Choose **Add** again and the next number is suggested.

## 4. Next step

Run [Part 1 of the test guide](testing.md#part-1-proof-of-concept): a read-only NovaLCT session through COM9. Day-to-day use is described in the [README](../README.md#daily-use).

To share this PC's own USB controllers (COM3–COM8) on the network instead, see [server mode](../README.md#server-mode-sharing-usb-controllers) and [Part 3 of the test guide](testing.md#part-3-server-mode-sharing-the-mctrl300s).

How the port behaves for NovaLCT:

- While the profile isn't connected, COM9 behaves like a serial port with nothing plugged in. CTS, DSR and DCD are low.
- Those lines rise once the controller has accepted the session.
- While connected, the tray menu shows whether NovaLCT has the port open and at what settings, e.g. "COM9 open at 115200 baud, 8N1".

## Troubleshooting

- **Virtual Port column says "Created but not running", or Device Manager shows Code 52.** Windows didn't accept the driver's signature. With a test build, check section 2 was done on this PC.
- **"Administrator approval was declined".** Nothing was changed. Choose **Create missing virtual ports…** in Settings to try again.
- **NovaLCT doesn't list COM9.** Check the port appears under *Ports (COM & LPT)* in Device Manager. Then restart NovaLCT, because it may only scan for ports when it starts.

## Upgrading

1. Right-click the tray icon and choose **Exit**.
2. Replace `NovaStarProxy.exe` with the new version.
3. Start it again.

Profiles and settings are kept in `%APPDATA%\NovaStarProxy\config.json`. If a release includes a newer driver, it is installed the next time a port is created.

Only one copy runs at a time. If you start a new version from another folder while an older one is still running, the new one says which version is running and offers **Close it and start this copy**. Version 1.0 doesn't have this: starting 1.0 while another copy runs only opens that copy's Settings window.

**From 1.0 to 1.1.** Version 1.1 is built on the VCNS Virtual COM Bridge, but uses the same settings folder, log files and virtual ports. Profiles carry over. If you turned off the Network Monitoring reminder in 1.0, it may appear once more: tick "Don't show this reminder again" to turn it off.

## Uninstalling

1. **Remove the virtual ports.** In Settings → GUI, remove each profile, choose **Save**, and accept the offer to remove the unused virtual ports.
2. **Switch server mode off**, if it's on. On the Server ports tab, untick **Share COM ports on the network** and choose **Save**. That removes the service, its firewall rules and any program copy it made in Program Files.
3. **Exit.** Right-click the tray icon and choose **Exit**.
4. **Delete the program files.** Delete `C:\Program Files\NovaStar Proxy` and the startup shortcut, if you made one.
5. **Optional: remove the driver package.** In an administrator prompt, run `pnputil /enum-drivers` and find the entry whose *Original Name* is `vcnsvcom.inf`. Then run `pnputil /delete-driver oemNN.inf /uninstall`, using that entry's published name.
6. **Optional: delete settings and logs.** Delete `%APPDATA%\NovaStarProxy` (settings) and `%LOCALAPPDATA%\NovaStarProxy` (logs).

## Appendix: com0com instead

The proxy can still use the older [com0com](https://sourceforge.net/projects/com0com/files/com0com/2.2.2.0/) null-modem driver. It does so for a build without the VCNS driver, and for ports you created with com0com yourself. When the build doesn't include the VCNS driver, Settings creates com0com port pairs instead.

Limitations of com0com:

- It's a kernel driver signed in 2010. Windows 10, and Windows 11 23H2 or earlier, load it with Secure Boot on.
- Windows 11 24H2, 25H2 and 26H1 stopped trusting such drivers from the April 2026 update. On those versions it may be blocked (Device Manager Code 52), possibly only after an evaluation period.
- Use only `com0com-2.2.2.0-x64-fre-signed.zip`. The 3.0.0.0 "signed" package uses a 2016 certificate that Windows rejects with Secure Boot on. The unsigned packages need test-signing mode.

To install it:

1. Run the package's `setup.exe` as administrator.
2. Accept the security prompt (publisher "Steven William Hatchett").
3. Untick the default `CNCA0 <-> CNCB0` pair if it's offered.

The **Proxy-side Port** column in Settings also lets the proxy use any other virtual serial driver's port pair.
