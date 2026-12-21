[Setup]
AppId=SplitPlay.Desktop
AppName=SplitPlay
AppVersion={#AppVersion}
AppPublisher=Bin2hellnbak
AppPublisherURL=https://github.com/Bin2hellnbak/SplitPlay
DefaultDirName={localappdata}\Programs\SplitPlay Desktop
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0.22000
DisableWelcomePage=yes
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=no
DisableReadyMemo=yes
UsePreviousAppDir=no
WizardStyle=modern
SetupIconFile=Assets\SplitPlay.ico
UninstallDisplayIcon={app}\SplitPlay.exe
UninstallDisplayName=SplitPlay
OutputDir=bin\feed
OutputBaseFilename=SplitPlay-Setup
VersionInfoVersion={#AppVersion}.0
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
RestartApplications=no

[Files]
Source: "bin\Payload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\SplitPlay"; Filename: "{app}\SplitPlay.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\SplitPlay"; Filename: "{app}\SplitPlay.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\SplitPlay.exe"; WorkingDir: "{app}"; Description: "Open SplitPlay"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
; Velopack manages these private subdirectories after setup. Settings live outside them.
Type: filesandordirs; Name: "{app}\packages"
Type: filesandordirs; Name: "{app}\current"
