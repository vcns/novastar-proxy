; NovaStar Proxy Setup: one self-extracting NovaStarProxy-<version>-setup.exe that installs, upgrades and uninstalls
; NovaStar Proxy in C:\Program Files\VCNS\NovaStarProxy. The build (.github/workflows/build.yml) compiles it with
; Inno Setup 6.3 or later:
;
;   ISCC /DAppVersion=1.2.0 /DPublishDir=<folder with NovaStarProxy.exe> [/DCertificate=<path>\vcom-test-signing.cer]
;        [/DOutputDir=<folder>] installer\NovaStarProxy.iss
;
; Certificate is given while the driver is signed with the project's own test certificate. Setup then offers to
; trust it, and leaves it beside the program for trusting by hand. The program's own --setup-* steps
; (src/NovaStarProxy/Setup/SetupSteps.cs) close running copies, stop and restart the server-mode service and move it
; from older copies; this script runs them around copying the program.
; It is ASCII only, so every Inno Setup version reads it the same way.

#ifndef AppVersion
  #error Give the version: ISCC /DAppVersion=major.minor.patch
#endif
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish\win-x64"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\setup"
#endif
#define ProgramFile "NovaStarProxy.exe"

[Setup]
; Never change AppId: it's how Setup recognises an earlier installation to upgrade.
AppId={{0889EC76-5A28-459D-BC11-C019F78C6B72}
AppName=NovaStar Proxy
AppVersion={#AppVersion}
AppVerName=NovaStar Proxy {#AppVersion}
AppPublisher=VCNS Tech Ltd
AppPublisherURL=https://vcns.github.io/novastar-proxy/
AppSupportURL=https://github.com/vcns/novastar-proxy/issues
AppUpdatesURL=https://github.com/vcns/novastar-proxy/releases
AppCopyright=Copyright (c) 2026 VCNS Tech Ltd
VersionInfoVersion={#AppVersion}
VersionInfoCompany=VCNS Tech Ltd
VersionInfoDescription=NovaStar Proxy Setup
VersionInfoProductName=NovaStar Proxy
VersionInfoProductVersion={#AppVersion}
DefaultDirName={commonpf64}\VCNS\NovaStarProxy
DisableDirPage=yes
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
SetupIconFile=..\src\NovaStarProxy\Assets\NovaStarProxy.ico
UninstallDisplayIcon={app}\{#ProgramFile}
UninstallDisplayName=NovaStar Proxy
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
ShowLanguageDialog=no
Compression=lzma2/max
SolidCompression=yes
OutputDir={#OutputDir}
OutputBaseFilename=NovaStarProxy-{#AppVersion}-setup
; The prepare step closes NovaStar Proxy and stops its service; Setup's own check for files in use is the fallback.
CloseApplications=force
RestartApplications=no
SetupLogging=yes

[Tasks]
Name: startup; Description: "Start NovaStar Proxy when anyone signs in to Windows"
Name: updates; Description: "Check for new versions, and offer to install them"
#ifdef Certificate
Name: trustcert; Description: "Trust the VCNS test certificate, which the virtual COM port driver is signed with. Windows won't install the driver without it."
#endif

[Files]
Source: "{#PublishDir}\{#ProgramFile}"; DestDir: "{app}"; Flags: ignoreversion
#ifdef Certificate
; Beside the program too, to trust it by hand if the option is unticked or certutil fails.
Source: "{#Certificate}"; DestDir: "{app}"; Flags: ignoreversion
#endif

[Icons]
Name: "{autoprograms}\NovaStar Proxy"; Filename: "{app}\{#ProgramFile}"; Comment: "Virtual COM ports for NovaLCT, and sharing USB controllers on the network"
Name: "{commonstartup}\NovaStar Proxy"; Filename: "{app}\{#ProgramFile}"; Tasks: startup

[InstallDelete]
; An upgrade with "Start ... when anyone signs in" unticked removes the shortcut an earlier installation made.
Type: files; Name: "{commonstartup}\NovaStar Proxy.lnk"; Tasks: not startup

[Registry]
; Read by the program: only the copy Setup installed checks for updates, and only while this option is on.
Root: HKLM; Subkey: "Software\VCNS"; Flags: uninsdeletekeyifempty
Root: HKLM; Subkey: "Software\VCNS\NovaStarProxy"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\VCNS\NovaStarProxy"; ValueType: string; ValueName: "InstallDir"; ValueData: "{app}"
Root: HKLM; Subkey: "Software\VCNS\NovaStarProxy"; ValueType: dword; ValueName: "CheckForUpdates"; ValueData: "1"; Tasks: updates
Root: HKLM; Subkey: "Software\VCNS\NovaStarProxy"; ValueType: dword; ValueName: "CheckForUpdates"; ValueData: "0"; Tasks: not updates

[Run]
Filename: "{app}\{#ProgramFile}"; Description: "Start NovaStar Proxy"; Flags: postinstall nowait skipifsilent runasoriginaluser

[UninstallRun]
; Closes the program and removes the server-mode service, if it runs this copy, before the file is deleted.
Filename: "{app}\{#ProgramFile}"; Parameters: "--setup-uninstall"; Flags: runhidden waituntilterminated; RunOnceId: "SetupUninstall"

[Code]
const
  StepSucceeded = 0;
  StepClosedRunningCopy = 2;

var
  ClosedRunningCopy: Boolean;

{ Runs one of the program's setup steps and copies what it reports into Setup's log. }
function RunSetupStep(const ExeFile, Step: String; var ResultCode: Integer): Boolean;
var
  Output: TExecOutput;
  I: Integer;
begin
  Log('Running ' + ExeFile + ' ' + Step);
  Result := ExecAndCaptureOutput(ExeFile, Step, '', SW_HIDE, ewWaitUntilTerminated, ResultCode, Output);
  if Result then
  begin
    for I := 0 to GetArrayLength(Output.StdOut) - 1 do
      Log('  ' + Output.StdOut[I]);
    for I := 0 to GetArrayLength(Output.StdErr) - 1 do
      Log('  ' + Output.StdErr[I]);
    Log(Step + ' ended with code ' + IntToStr(ResultCode) + '.');
  end
  else
    Log(Step + ' couldn''t be run: ' + SysErrorMessage(ResultCode));
end;

{ Before any file is copied: the new version's prepare step closes NovaStar Proxy and stops the server-mode service. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Result := '';
  ExtractTemporaryFile('{#ProgramFile}');
  if not RunSetupStep(ExpandConstant('{tmp}\{#ProgramFile}'), '--setup-prepare', ResultCode) then
    Result := 'Setup couldn''t run NovaStar Proxy to prepare the installation: ' + SysErrorMessage(ResultCode)
  else if ResultCode = StepClosedRunningCopy then
    ClosedRunningCopy := True
  else if ResultCode <> StepSucceeded then
    Result := 'NovaStar Proxy or its server-mode service couldn''t be stopped. Exit NovaStar Proxy, then run Setup again. '
      + 'Setup''s log has the details.';
end;

#ifdef Certificate
procedure TrustTestCertificate;
var
  Certificate, Store: String;
  I, ResultCode: Integer;
begin
  Certificate := ExpandConstant('{app}\vcom-test-signing.cer');
  for I := 0 to 1 do
  begin
    if I = 0 then
      Store := 'Root'
    else
      Store := 'TrustedPublisher';
    if Exec(ExpandConstant('{sys}\certutil.exe'), '-f -addstore ' + Store + ' "' + Certificate + '"', '', SW_HIDE,
      ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) then
      Log('Trusted the VCNS test certificate in the local machine''s ' + Store + ' store.')
    else
    begin
      Log('certutil couldn''t add the test certificate to the ' + Store + ' store: code ' + IntToStr(ResultCode) + '.');
      SuppressibleMsgBox('Setup couldn''t add the VCNS test certificate to the ' + Store + ' store, so Windows may refuse '
        + 'the virtual COM port driver. See "Trust the test certificate" in the installation guide.', mbError, MB_OK, IDOK);
    end;
  end;
end;
#endif

{ Versions 1.0 and 1.1 were copied by hand to C:\Program Files\NovaStar Proxy, which the finish step removes, often
  with a Startup shortcut that would then show an error at every sign-in. A 32-bit process may see such a shortcut's
  target under Program Files (x86), so only the end of the path is compared. }
procedure RemoveOldStartupShortcuts;
var
  Shell, Shortcut: Variant;
  Folders: TArrayOfString;
  FindRec: TFindRec;
  LinkFile, Target, OldEnding: String;
  I: Integer;
begin
  OldEnding := '\NovaStar Proxy\{#ProgramFile}';
  SetArrayLength(Folders, 2);
  Folders[0] := ExpandConstant('{userstartup}');
  Folders[1] := ExpandConstant('{commonstartup}');
  try
    Shell := CreateOleObject('WScript.Shell');
    for I := 0 to 1 do
      if FindFirst(Folders[I] + '\*.lnk', FindRec) then
      try
        repeat
          LinkFile := Folders[I] + '\' + FindRec.Name;
          Shortcut := Shell.CreateShortcut(LinkFile);
          Target := Shortcut.TargetPath;
          if (Length(Target) >= Length(OldEnding))
            and (CompareText(Copy(Target, Length(Target) - Length(OldEnding) + 1, Length(OldEnding)), OldEnding) = 0)
            and DeleteFile(LinkFile) then
            Log('Removed the old shortcut ' + LinkFile + ', which started ' + Target + '.');
        until not FindNext(FindRec);
      finally
        FindClose(FindRec);
      end;
  except
    Log('Couldn''t look for old Startup shortcuts: ' + GetExceptionMessage);
  end;
end;

{ After the program is copied: trust the driver's certificate, move server mode to this copy and start it, tidy up
  after earlier versions and, after a silent update, start the program again for the user it was closed for. }
procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep <> ssPostInstall then
    Exit;
#ifdef Certificate
  if WizardIsTaskSelected('trustcert') then
    TrustTestCertificate;
#endif
  if not RunSetupStep(ExpandConstant('{app}\{#ProgramFile}'), '--setup-finish', ResultCode)
    or (ResultCode <> StepSucceeded) then
    SuppressibleMsgBox('NovaStar Proxy is installed, but its server-mode service couldn''t be moved to it or started. '
      + 'Open NovaStar Proxy''s Settings, go to Server ports and choose Save to set server mode up again. '
      + 'Setup''s log has the details.', mbError, MB_OK, IDOK);
  RemoveOldStartupShortcuts;
  if WizardSilent and ClosedRunningCopy then
    ExecAsOriginalUser(ExpandConstant('{app}\{#ProgramFile}'), '', '', SW_SHOWNORMAL, ewNoWait, ResultCode);
end;
