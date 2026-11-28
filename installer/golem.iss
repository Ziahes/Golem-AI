; ─────────────────────────────────────────────────────────────────────────────
;  Golem — Windows installer (Inno Setup 6)
;
;  1. Publish the app:
;       dotnet publish src/Golem.App -c Release -r win-x64 --self-contained true ^
;         -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
;         -p:DebugType=none -o publish\win-x64
;  2. Build the installer:
;       ISCC.exe installer\golem.iss
;     → publish\Golem-Setup-v<version>-win-x64.exe
;
;  The version is read from Golem.exe, so it always matches Directory.Build.props.
; ─────────────────────────────────────────────────────────────────────────────

#define MyAppName      "Golem"
#define MyAppPublisher "Ziahes"
#define MyAppURL       "https://github.com/Ziahes/Golem-AI"
#define MyAppExeName   "Golem.exe"
#define SourceExe      "..\publish\win-x64\" + MyAppExeName

#if !FileExists(SourceExe)
  #error "publish\win-x64\Golem.exe not found. Run dotnet publish first (see the top of this file)."
#endif

#define FileVer      GetVersionNumbersString(SourceExe)
#define MyAppVersion Copy(FileVer, 1, RPos(".", FileVer) - 1)

[Setup]
AppId={{6F1C2B7E-4A3D-4E8B-9C21-0D5A7E3F9B42}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
VersionInfoVersion={#FileVer}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; Per-user install by default (no administrator prompt); can be switched to all users.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\publish
OutputBaseFilename=Golem-Setup-v{#MyAppVersion}-win-x64
SetupIconFile=..\src\Golem.App\Assets\golem.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; Golem may be running in the tray: close it before updating or uninstalling.
CloseApplications=force
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[CustomMessages]
english.StartupTask=Start Golem with Windows (in the system tray)
spanish.StartupTask=Iniciar Golem con Windows (en la bandeja del sistema)
english.StartupGroup=Startup:
spanish.StartupGroup=Inicio:
english.DeleteData=Do you also want to delete your conversations and settings?%n%nThey are stored in %1
spanish.DeleteData=¿Quieres borrar también tus conversaciones y ajustes?%n%nEstán guardados en %1

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "startup"; Description: "{cm:StartupTask}"; GroupDescription: "{cm:StartupGroup}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; Start with Windows: opens hidden in the tray (--tray).
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#MyAppName}"; ValueData: """{app}\{#MyAppExeName}"" --tray"; Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent
; Updates started from Golem run silently: reopen Golem when they finish.
Filename: "{app}\{#MyAppExeName}"; Flags: nowait; Check: WizardSilent

[UninstallRun]
; Fallback in case Golem is still running in the tray.
Filename: "{sys}\taskkill.exe"; Parameters: "/f /im {#MyAppExeName}"; Flags: runhidden; RunOnceId: "CloseGolem"

[Code]
// When updating without the startup task, remove the old startup entry.
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and (not WizardIsTaskSelected('startup')) then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', '{#MyAppName}');
end;

// Conversations and settings live in %APPDATA%\Golem-AI. They are kept unless the user says otherwise.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep <> usPostUninstall then Exit;

  DataDir := ExpandConstant('{userappdata}\Golem-AI');
  if not DirExists(DataDir) then Exit;

  if UninstallSilent then Exit;

  if MsgBox(FmtMessage(CustomMessage('DeleteData'), [DataDir]), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
    DelTree(DataDir, True, True, True);
end;
