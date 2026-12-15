; Per-user installer (no admin). Build sercomd.exe first, then: ISCC sercomd.iss
#define AppVersion GetStringFileInfo(AddBackslash(SourcePath) + "sercomd.exe", "ProductVersion")

[Setup]
AppId={{A128A165-13B8-400E-BE1B-1F6361385027}
AppName=sercomd
AppVersion={#AppVersion}
AppPublisher=tactical-snacks
AppPublisherURL=https://github.com/tactical-snacks/sercomd
PrivilegesRequired=lowest
DefaultDirName={autopf}\sercomd
DisableProgramGroupPage=yes
SetupIconFile=sercomd.ico
UninstallDisplayIcon={app}\sercomd.exe
OutputDir=dist
OutputBaseFilename=sercomd-setup-{#AppVersion}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

[Tasks]
Name: startup; Description: "Start at login"

[Files]
Source: "sercomd.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\sercomd"; Filename: "{app}\sercomd.exe"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "sercomd"; ValueData: """{app}\sercomd.exe"""; Tasks: startup

[Run]
Filename: "{app}\sercomd.exe"; Description: "Start sercomd"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\sercomd.ini"
Type: files; Name: "{app}\sercomd.log"

[Code]
procedure StopSercomd();
var Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/im sercomd.exe /f', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

// The tray app has no window that Restart Manager can close, so stop it directly.
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopSercomd();
  Result := '';
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step = usUninstall then
  begin
    StopSercomd();
    // Also set by the tray menu's "Start at login", not only by the installer task.
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'sercomd');
  end;
end;
