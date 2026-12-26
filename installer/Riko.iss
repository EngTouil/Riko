; Riko installer (Inno Setup 6 or 7, free: https://jrsoftware.org/isinfo.php)
; Built by publish.bat. Installs just for the current user: no admin rights needed.

#define AppName "Riko"
#define AppVersion "1.6.0"
#define AppPublisher "Mohammed Touil"
#define AppUrl "https://github.com/EngTouil/Riko"

[Setup]
AppId={{6B0E7E52-3C1F-4C5E-9A61-52494B4F0001}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}
DefaultDirName={localappdata}\Programs\Riko
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
OutputDir=..\publish
OutputBaseFilename=RikoSetup-{#AppVersion}
SetupIconFile=..\assets\icon\riko.ico
UninstallDisplayIcon={app}\Riko.exe
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Riko must be closed to install over it or to uninstall it (it holds this mutex while running).
AppMutex=Riko.DesktopPet.SingleInstance
CloseApplications=yes

[Tasks]
Name: "desktopicon"; Description: "Put a Riko shortcut on my desktop"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "..\publish\Riko.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish\music\*.mp3"; DestDir: "{app}\music"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\Riko.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\Riko.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Riko.exe"; Description: "Start Riko now"; Flags: nowait postinstall skipifsilent

[Code]
// On uninstall: take Riko out of "start with Windows", then ask about its memories.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'Riko');

  if CurUninstallStep = usPostUninstall then
  begin
    DataDir := ExpandConstant('{userappdata}\Riko');
    if DirExists(DataDir) then
      if MsgBox('Also delete Riko''s memories?' + #13#10 + #13#10 +
                'Your settings, to-do list, Riko''s mood and your bond, and the friend bird.' + #13#10 +
                'Choose No to keep them in case you install Riko again.',
                mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(DataDir, True, True, True);
  end;
end;
