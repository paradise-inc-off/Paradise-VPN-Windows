#ifndef AppVersion
  #define AppVersion "2.0.1"
#endif
#ifndef AppFileVersion
  #define AppFileVersion "2.0.1.0"
#endif

[Setup]
AppId={{90B82110-AC6D-4BB3-AC84-9B7471814B1E}
AppName=Paradise VPN
AppVersion={#AppVersion}
AppVerName=Paradise VPN {#AppVersion}
VersionInfoVersion={#AppFileVersion}
VersionInfoCompany=Paradise VPN
VersionInfoDescription=Paradise VPN for Windows installer
VersionInfoProductName=Paradise VPN
VersionInfoProductVersion={#AppVersion}
DefaultDirName={autopf}\Paradise VPN
DisableDirPage=yes
UsePreviousAppDir=no
DefaultGroupName=Paradise VPN
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\artifacts\installer
OutputBaseFilename=ParadiseVPN-Setup-{#AppVersion}-x64
SetupIconFile=..\src\ParadiseVPN.App\Assets\ParadiseVPN.ico
UninstallDisplayIcon={app}\ParadiseVPN.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
#ifndef UnsignedBuild
SignedUninstaller=yes
SignTool=paradisesign
#endif

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\artifacts\ParadiseVPN-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Paradise VPN"; Filename: "{app}\ParadiseVPN.exe"; WorkingDir: "{app}"; AppUserModelID: "ParadiseVPN.Desktop"
Name: "{autodesktop}\Paradise VPN"; Filename: "{app}\ParadiseVPN.exe"; WorkingDir: "{app}"; AppUserModelID: "ParadiseVPN.Desktop"; Tasks: desktopicon

[Run]
Filename: "{app}\ParadiseVPN.exe"; Description: "{cm:LaunchProgram,Paradise VPN}"; Flags: nowait postinstall skipifsilent runasoriginaluser
