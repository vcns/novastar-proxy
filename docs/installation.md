# Installing NovaStar Proxy

NovaStar Proxy includes its own virtual COM port driver, the [VCNS virtual COM driver](https://github.com/vcns/virtual-com). It is a user-mode driver, so it works on Windows 10 and 11 with Secure Boot on, needs no test-signing mode, and is unaffected by Windows 11's 2026 removal of trust for older kernel drivers. There is nothing else to install. Creating or removing a virtual port asks for administrator approval once each time; everything else runs as a normal user.

Allow about 10 minutes. Then do the proof-of-concept test in [testing.md](testing.md#part-1-proof-of-concept).

> **Until VCNS Tech Ltd's production signing certificate is in place**, builds carry a driver signed with a *test* certificate. Windows installs it only on PCs that trust that certificate. Section 2 covers this temporary step.

## Requirements

- Windows 10 version 1809 or later, or Windows 11, 64-bit.
- An account that can approve administrator prompts, for creating ports.

## 1. Install the program

1. Download **`NovaStarProxy-<version>-setup.exe`** from the [latest release](https://github.com/vcns/novastar-proxy/releases/latest) and run it. Until Setup is code-signed, SmartScreen may warn: choose **More info → Run anyway**. Then approve the administrator prompt.
2. Accept the licence, and choose the options. All are ticked to begin with:
   - **Start NovaStar Proxy when anyone signs in to Windows.**
   - **Check for new versions, and offer to install them.** See [Updates](#updates).
   - **Trust the VCNS test certificate**, for test builds only. Section 2 explains it.
3. Choose **Install**. NovaStar Proxy goes in `C:\Program Files\VCNS\NovaStarProxy`, with a Start menu shortcut and an entry in **Settings → Apps → Installed apps**. Leave **Start NovaStar Proxy** ticked and choose **Finish**.
4. A connector icon appears in the notification area. If you don't see it, click the **^** arrow by the clock. To keep it visible, go to Settings → Personalisation → Taskbar → Other system tray icons and turn on NovaStar Proxy.

To install without questions, for example from a script, run `NovaStarProxy-<version>-setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART` as administrator. Add `/MERGETASKS="!startup"` or `/MERGETASKS="!updates"` to untick an option.

Upgrading from 1.1 or earlier? Run Setup the same way: see [From 1.1 or earlier](#from-11-or-earlier).

## 2. Test builds only: trust the test certificate

Skip this section for production-signed builds.

Setup's **Trust the VCNS test certificate** option does this for you. It adds `vcom-test-signing.cer`, the certificate the release's driver is signed with, to the PC's *Trusted Root Certification Authorities* and *Trusted Publishers*. Setup also leaves that file beside the program, in `C:\Program Files\VCNS\NovaStarProxy`.

To do it by hand instead, for example if you unticked the option, open an **administrator** PowerShell, go to that folder with `cd 'C:\Program Files\VCNS\NovaStarProxy'` and run:

```powershell
Import-Certificate -FilePath .\vcom-test-signing.cer -CertStoreLocation Cert:\LocalMachine\Root
Import-Certificate -FilePath .\vcom-test-signing.cer -CertStoreLocation Cert:\LocalMachine\TrustedPublisher
```

This tells Windows to trust software signed with that certificate on this PC. Uninstalling NovaStar Proxy leaves the trust in place, because other VCNS tools may use it. Remove it when testing is over:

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

### Updates

The installed program checks for a newer release a minute after it starts, then once a day. When there is one, it asks:

- **Install now.** It downloads Setup from the release and checks it against the release's `SHA256SUMS.txt`. Windows asks for administrator approval. Setup then closes NovaStar Proxy, which ends any connection in progress, updates the program, starts the server-mode service again if server mode is on, and starts NovaStar Proxy again.
- **Later.** It asks again the next day.
- **Skip this version.** It doesn't offer that version again, only later ones.

Only the copy Setup installed checks, and only while Setup's **Check for new versions** option is on: run Setup again to change it. The check's own log is `%LOCALAPPDATA%\NovaStarProxy\logs\updates.log`. With nobody signed in, nothing checks: the server-mode service is updated with the program, the next time someone installs an update.

To update by hand, run the newer Setup. It keeps the options chosen last time.

Profiles and settings are kept in `%APPDATA%\NovaStarProxy\config.json`. If a release includes a newer driver, it is installed the next time a port is created.

### From 1.1 or earlier

Run Setup once, as in section 1. It:

- closes the running copy and installs NovaStar Proxy in `C:\Program Files\VCNS\NovaStarProxy`;
- moves server mode, if it's on, to the new program: the service and its firewall rules run it from then on, and the service starts again with its settings unchanged;
- removes the copy in `C:\Program Files\NovaStar Proxy`, and any shortcut to it in a Startup folder.

Profiles, settings and virtual ports carry over. If you turned off the Network Monitoring reminder in 1.0, it may appear once more: tick "Don't show this reminder again" to turn it off.

### Without Setup

Releases carry only Setup, but the program it installs, `NovaStarProxy.exe`, is a single self-contained file that also runs on its own from any folder, for example copied from `C:\Program Files\VCNS\NovaStarProxy`. A copy used that way doesn't update itself: to upgrade it, exit it from the tray icon, replace the file with the newer one and start it again.

Only one copy runs at a time. If you start a new version from another folder while an older one is still running, the new one says which version is running and offers **Close it and start this copy**. Version 1.0 doesn't have this: starting 1.0 while another copy runs only opens that copy's Settings window.

## Uninstalling

1. **Remove the virtual ports.** In Settings → GUI, remove each profile, choose **Save**, and accept the offer to remove the unused virtual ports. Uninstalling doesn't remove them.
2. **Uninstall NovaStar Proxy.** In **Settings → Apps → Installed apps**, find **NovaStar Proxy** and choose **Uninstall**. It closes NovaStar Proxy and, if server mode is on, removes its service and firewall rules. Then it deletes the program, its shortcuts and Setup's settings.
   - For a copy used without Setup, switch server mode off instead: on the Server ports tab, untick **Share COM ports on the network** and choose **Save**. That removes the service, its firewall rules and any program copy it made in Program Files. Then exit it from the tray icon and delete the file and any shortcut to it.
3. **Optional: remove the driver package.** In an administrator prompt, run `pnputil /enum-drivers` and find the entry whose *Original Name* is `vcnsvcom.inf`. Then run `pnputil /delete-driver oemNN.inf /uninstall`, using that entry's published name.
4. **Optional: delete settings and logs.** Delete `%APPDATA%\NovaStarProxy` (settings), `%LOCALAPPDATA%\NovaStarProxy` (logs and the update check's choices) and `%ProgramData%\NovaStarProxy` (server mode's settings and logs).
5. **Optional: remove the trust in the test certificate**, with the command in section 2.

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
