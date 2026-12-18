<#
.SYNOPSIS
    Tests Setup end to end, as the build does on its throwaway Windows machine: an upgrade from a copy installed the
    1.1 way with server mode on, a repeat installation with options changed, and uninstalling.

.DESCRIPTION
    It changes Program Files, a Windows service, firewall rules, Startup shortcuts and, with -Certificate, the
    machine's trusted certificates. Don't run it on a PC you use. Run it as administrator.

.PARAMETER Setup
    NovaStarProxy-<version>-setup.exe.

.PARAMETER Program
    The NovaStarProxy.exe that Setup carries, to stand in for a copy installed the 1.1 way.

.PARAMETER ComPort
    An existing COM port for server mode to share.

.PARAMETER Certificate
    Setup offers to trust the driver's test certificate and leaves it beside the program: check it does both.
#>
param(
    [Parameter(Mandatory)] [string] $Setup,
    [Parameter(Mandatory)] [string] $Program,
    [string] $ComPort = 'COM20',
    [switch] $Certificate
)
$ErrorActionPreference = 'Stop'
$Setup = (Resolve-Path $Setup).Path
$Program = (Resolve-Path $Program).Path

$legacy = Join-Path $env:ProgramFiles 'NovaStar Proxy'
$legacyExe = Join-Path $legacy 'NovaStarProxy.exe'
$app = Join-Path $env:ProgramFiles 'VCNS\NovaStarProxy'
$installed = Join-Path $app 'NovaStarProxy.exe'
$service = 'NovaStarProxyServer'
$rule = 'NovaStar Proxy server'
$tcpPort = 5220
$settingsKey = 'HKLM:\SOFTWARE\VCNS\NovaStarProxy'
$uninstallKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{0889EC76-5A28-459D-BC11-C019F78C6B72}_is1'
$startupShortcut = Join-Path ([Environment]::GetFolderPath('CommonStartup')) 'NovaStar Proxy.lnk'
$oldShortcut = Join-Path ([Environment]::GetFolderPath('CommonStartup')) 'NovaStar Proxy 1.1.lnk'
$menuShortcut = Join-Path ([Environment]::GetFolderPath('CommonPrograms')) 'NovaStar Proxy.lnk'
$work = New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) "novastar-setup-test-$PID") -Force

function Check([bool] $Condition, [string] $What) {
    if (-not $Condition) { throw "FAILED: $What" }
    Write-Host "ok    $What"
}

function Wait-Until([scriptblock] $Condition, [int] $Seconds = 30) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while (-not (& $Condition)) {
        if ((Get-Date) -gt $deadline) { return $false }
        Start-Sleep -Milliseconds 500
    }
    return $true
}

function Invoke-Installer([string] $Exe, [string] $Name, [string[]] $Arguments = @()) {
    $log = Join-Path $work "$Name.log"
    # Not Start-Process -Wait: that also waits for every process Setup starts, including the program it starts again,
    # which keeps running. Allow 5 minutes, then fail with the log rather than hang.
    $process = Start-Process $Exe -ArgumentList (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"") + $Arguments) -PassThru
    $null = $process.Handle # keeps the exit code readable after the process ends
    $finished = $process.WaitForExit(300000)
    Write-Host "::group::$Name log"
    if (Test-Path $log) { Get-Content $log }
    Write-Host '::endgroup::'
    Check $finished "$Name finished within 5 minutes"
    Check ($process.ExitCode -eq 0) "$Name succeeded (exit code $($process.ExitCode))"
}

function Get-ServiceProgram {
    $path = (Get-CimInstance Win32_Service -Filter "Name='$service'").PathName
    if ($path -match '^"([^"]+)"') { $Matches[1] } else { ($path -split ' ')[0] }
}

function Get-RulePrograms {
    @(Get-NetFirewallRule -DisplayName $rule -ErrorAction SilentlyContinue | Get-NetFirewallApplicationFilter |
        ForEach-Object { [Environment]::ExpandEnvironmentVariables($_.Program) })
}

function Test-Listening { [bool](Get-NetTCPConnection -LocalPort $tcpPort -State Listen -ErrorAction SilentlyContinue) }

function Get-TrayCopies([string] $Path) {
    @(Get-Process NovaStarProxy -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -ne 0 -and $_.Path -eq $Path })
}

function Start-TrayCopy([string] $Path) {
    Start-Process $Path | Out-Null
    $started = Wait-Until { (Get-TrayCopies $Path).Count -gt 0 } 10
    if ($started) { Start-Sleep -Seconds 3 } # let it take the single-instance lock and listen for Setup's exit request
    else { Write-Host "::notice::NovaStar Proxy's tray program didn't start on this machine, so closing and restarting it isn't tested." }
    return $started
}

# 1. A copy installed the 1.1 way: copied by hand to C:\Program Files\NovaStar Proxy, server mode turned on with that
#    copy's own elevated helper (as Settings does), a shortcut in the Startup folder, and the tray program running.
New-Item -ItemType Directory $legacy -Force | Out-Null
Copy-Item $Program $legacyExe
$job = Join-Path $work 'server-job.json'
@{ Server = @{ Enabled = $true; Ports = @(@{
    Enabled = $true; ComPort = $ComPort; Label = 'Setup test'; TcpPort = $tcpPort; ListenAddress = '0.0.0.0'; AllowedClients = @('0.0.0.0/0')
}) } } | ConvertTo-Json -Depth 5 | Set-Content $job
$helper = Start-Process $legacyExe -ArgumentList '--port-task', "`"$job`"" -PassThru
$null = $helper.Handle
Check $helper.WaitForExit(120000) 'the 1.1-style copy applied the server settings within 2 minutes'
if (Test-Path "$job.result") { (Get-Content "$job.result" | ConvertFrom-Json).Log }
Check ($helper.ExitCode -eq 0) 'the 1.1-style copy turned server mode on'
Check ((Get-ServiceProgram) -eq $legacyExe) "server mode runs $legacyExe"
Check (Wait-Until { Test-Listening }) "server mode shares $ComPort on TCP $tcpPort"

$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($oldShortcut)
$link.TargetPath = $legacyExe
$link.Save()

if ($Certificate) {
    # The build trusted it to install the driver; remove it so Setup's own trust is tested.
    Get-ChildItem Cert:\LocalMachine\Root, Cert:\LocalMachine\TrustedPublisher |
        Where-Object Subject -like 'CN=VCNS Virtual COM*' | Remove-Item
}
$trayTested = Start-TrayCopy $legacyExe

# 2. Setup, silently, as the update check runs it.
Invoke-Installer $Setup 'install'
Check (Test-Path $installed) "installed in $app"
Check ((Get-Item $installed).VersionInfo.ProductVersion -eq (Get-Item $Program).VersionInfo.ProductVersion) 'installed the program Setup carries'
$settings = Get-ItemProperty $settingsKey
Check ($settings.InstallDir -eq $app) 'recorded where it is installed'
Check ($settings.CheckForUpdates -eq 1) 'update checks are on'
Check ((Get-ItemProperty $uninstallKey).DisplayName -eq 'NovaStar Proxy') 'is listed in Apps & features'
Check (Test-Path $menuShortcut) 'has a Start menu shortcut'
Check (Test-Path $startupShortcut) 'starts when anyone signs in'
Check ((Get-ServiceProgram) -eq $installed) 'server mode runs the installed program'
Check ((Get-Service $service).Status -eq 'Running') 'server mode is running again'
Check (Wait-Until { Test-Listening }) "server mode shares $ComPort on TCP $tcpPort again"
$programs = Get-RulePrograms
Check ($programs.Count -gt 0 -and @($programs | Where-Object { $_ -ne $installed }).Count -eq 0) 'the firewall rules name the installed program'
Check (-not (Test-Path $legacy)) "removed the 1.1-style copy and $legacy"
Check (-not (Test-Path $oldShortcut)) "removed the Startup shortcut to the 1.1-style copy"
if ($Certificate) {
    Check (Test-Path (Join-Path $app 'vcom-test-signing.cer')) 'left the test certificate beside the program'
    foreach ($store in 'Root', 'TrustedPublisher') {
        Check ([bool](Get-ChildItem "Cert:\LocalMachine\$store" | Where-Object Subject -like 'CN=VCNS Virtual COM*')) "trusts the test certificate ($store)"
    }
}
if ($trayTested) {
    Check ((Get-TrayCopies $legacyExe).Count -eq 0) 'closed the running 1.1-style copy'
    Check (Wait-Until { (Get-TrayCopies $installed).Count -gt 0 } 15) 'started the installed program again after the silent update'
}

# 3. Setup again, with the startup shortcut and update checks unticked, while the installed program runs.
Invoke-Installer $Setup 'reinstall' @('/MERGETASKS="!startup,!updates"')
Check (-not (Test-Path $startupShortcut)) 'no longer starts at sign-in'
Check ((Get-ItemProperty $settingsKey).CheckForUpdates -eq 0) 'update checks are off'
Check ((Get-Service $service).Status -eq 'Running') 'server mode is running after reinstalling'
Check (Wait-Until { Test-Listening }) "server mode shares $ComPort after reinstalling"
if ($trayTested) {
    Check (Wait-Until { (Get-TrayCopies $installed).Count -gt 0 } 15) 'started the program again after reinstalling'
}

# 4. Uninstall. The uninstaller hands over to a copy of itself in %TEMP%, so wait for its work to show.
$uninstaller = Join-Path $app 'unins000.exe'
Invoke-Installer $uninstaller 'uninstall'
Check (Wait-Until { -not (Test-Path $uninstallKey) } 60) 'is no longer listed in Apps & features'
Check (Wait-Until { -not (Test-Path $app) } 30) "removed $app"
Check (-not (Get-Service $service -ErrorAction SilentlyContinue)) 'removed the server-mode service'
Check ((Get-RulePrograms).Count -eq 0) "removed the firewall rules"
Check (-not (Test-Path $settingsKey)) 'removed its registry values'
Check (-not (Test-Path $menuShortcut)) 'removed the Start menu shortcut'
Check (@(Get-Process NovaStarProxy -ErrorAction SilentlyContinue).Count -eq 0) 'NovaStar Proxy is not running'
Write-Host 'Setup passed every check.'
