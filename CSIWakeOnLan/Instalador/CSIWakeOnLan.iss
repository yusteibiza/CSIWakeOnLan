#define MiApp "CSIWakeOnLan"
#define MiVersion "1.0.0"

[Setup]
AppId={{6C0E4F2A-3B7D-4A91-9C5E-8E2F1D6A7B3C}
AppName={#MiApp}
AppVersion={#MiVersion}
AppVerName={#MiApp} {#MiVersion}
AppPublisher=CSI Software de Gestión
AppPublisherURL=https://github.com/yusteibiza/CSIWakeOnLan
DefaultDirName={autopf}\CSIWakeOnLan
DefaultGroupName={#MiApp}
DisableProgramGroupPage=yes
OutputDir=..\..\dist
OutputBaseFilename=CSIWakeOnLan-Setup
SetupIconFile=..\Assets\CSIWakeOnLan.ico
UninstallDisplayIcon={app}\CSIWakeOnLan.exe
UninstallDisplayName={#MiApp}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
CloseApplications=yes
RestartApplications=no
VersionInfoVersion=1.0.0.0
VersionInfoCompany=CSI Software de Gestión
VersionInfoDescription=Instalador de CSIWakeOnLan
VersionInfoProductName={#MiApp}

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos:"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MiApp}"; Filename: "{app}\CSIWakeOnLan.exe"; WorkingDir: "{app}"
Name: "{group}\Desinstalar {#MiApp}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MiApp}"; Filename: "{app}\CSIWakeOnLan.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\CSIWakeOnLan.exe"; Description: "Abrir {#MiApp}"; Flags: postinstall nowait skipifsilent
