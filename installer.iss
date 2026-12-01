#define AppName "iRacing Radar Control Centre"
#define AppVersion "0.1.0"
#define AppPublisher "SilentRPM"
#define AppExeName "iRacingRadar.exe"

[Setup]
AppId={{D61E2F8D-5A12-46B7-91C7-7E61B6C38D0A}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\SilentRPM\iRacing Radar
DefaultGroupName={#AppName}
OutputDir=dist
OutputBaseFilename=iRacing-Radar-Setup
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=lowest
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#AppExeName}

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Icons]
Name: "{group}\iRacing Radar Control Centre"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\iRacing Radar Control Centre"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Launch iRacing Radar Control Centre"; Flags: nowait postinstall skipifsilent
