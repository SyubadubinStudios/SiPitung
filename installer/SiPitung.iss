; Si Pitung: Legends of Batavia — Inno Setup 6 Windows Installer Script
; Created by Ariana Mischa Fadhila from Syubadubin Studios

#ifndef AppVersion
  #define AppVersion "1.2.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\dist\staging\win-x64"
#endif
#ifndef OutputDir
  #define OutputDir "..\dist\v1.2.0"
#endif

#define AppName "Si Pitung: Legends of Batavia"
#define AppPublisher "Syubadubin Studios (Ariana Mischa Fadhila)"
#define AppURL "https://github.com/SyubadubinStudios/SiPitung"
#define AppExeName "SiPitung.exe"

[Setup]
AppId={{8F4E29A1-6C74-4D31-9A0B-517D8E2F4C10}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} v{#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
AppUpdatesURL={#AppURL}/releases
DefaultDirName={autopf}\Syubadubin Studios\Si Pitung
DefaultGroupName={#AppName}
AllowNoIcons=yes
LicenseFile=..\LICENSE
OutputDir={#OutputDir}
OutputBaseFilename=SiPitung-v{#AppVersion}-win-x64-Setup
SetupIconFile=..\assets\art\SiPitung.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DisableProgramGroupPage=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\assets\art\SiPitung.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\SiPitung.ico"; Comment: "Si Pitung: Legends of Batavia — Syubadubin Studios"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\SiPitung.ico"; Comment: "Si Pitung: Legends of Batavia — Syubadubin Studios"; Tasks: desktopicon
Name: "{autoprograms}\Uninstall {#AppName}"; Filename: "{uninstallexe}"

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
