#define AppName "RPM Radar"
#define AppVersion "0.1.0"
#define AppPublisher "SilentRPM"
#define AppExeName "RPMRadar.exe"

[Setup]
AppId={{D61E2F8D-5A12-46B7-91C7-7E61B6C38D0A}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\SilentRPM\RPM Radar
DefaultGroupName={#AppName}
OutputDir=dist
OutputBaseFilename=RPM-Radar-Setup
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
Name: "{group}\RPM Radar"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\RPM Radar"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Launch RPM Radar"; Flags: nowait postinstall skipifsilent
