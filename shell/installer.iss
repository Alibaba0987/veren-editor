[Setup]
SetupIconFile=veren.ico
AppName=VEREN Video Editor
AppVersion=1.9.8
DefaultDirName={autopf}\VEREN
DefaultGroupName=VEREN Video Editor
OutputDir=..\dist
OutputBaseFilename=VEREN-Setup
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
UninstallDisplayName=VEREN Video Editor

[Tasks]
Name: "desktopicon"; Description: "Buat shortcut di Desktop"; GroupDescription: "Shortcut:"

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "repo.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\index.html"; DestDir: "{app}\app"; Flags: ignoreversion
Source: "..\manifest.json"; DestDir: "{app}\app"; Flags: ignoreversion

[Icons]
Name: "{group}\VEREN Video Editor"; Filename: "{app}\VEREN.exe"
Name: "{autodesktop}\VEREN Video Editor"; Filename: "{app}\VEREN.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\VEREN.exe"; Description: "Buka VEREN sekarang"; Flags: nowait postinstall skipifsilent
