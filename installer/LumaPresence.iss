#ifndef AppVersion
  #define AppVersion "1.1.0"
#endif

#define MyAppName "LumaPresence"
#define MyAppPublisher "friendcodes"
[Setup]
AppId={{9A4F1C21-6E3B-4F0A-9C77-5B2D18E4A310}
AppName={#MyAppName}
AppVersion={#AppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL=https://github.com/friendcodes/LumaPresence
AppSupportURL=https://github.com/friendcodes/LumaPresence/issues
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
OutputDir=..\dist
OutputBaseFilename=LumaPresence-v{#AppVersion}-setup
Compression=lzma2/max
SolidCompression=yes
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
SetupIconFile=..\LumaPresence\Resources\favicon.ico
Uninstallable=yes
CreateUninstallRegKey=yes
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\LumaPresence.exe
CloseApplications=yes
RestartApplications=no
AppMutex=LumaPresence-FriendCodes-SingleInstance
[Files]
Source: "..\build\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\LumaPresence.exe"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\LumaPresence.exe"; Tasks: desktopicon
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
[Run]
Filename: "{app}\LumaPresence.exe"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent
