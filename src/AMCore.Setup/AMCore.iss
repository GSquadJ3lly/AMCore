#ifndef AppVersion
#error AppVersion is required
#endif
[Setup]
AppId={{77095D6B-7236-4423-8D94-4EFB4C00DD11}
AppName=AMCore
AppVersion={#AppVersion}
AppPublisher=AMCore
VersionInfoVersion={#AppVersion}.0
DefaultDirName={localappdata}\Programs\AMCore
DefaultGroupName=AMCore
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\..\artifacts\installer
OutputBaseFilename=AMCore-{#AppVersion}-Setup-x64
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\AMCore.Desktop.exe
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no
[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
[Files]
Source: "..\..\artifacts\win-x64\AMCore.Desktop.exe"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\AMCore Leitstelle"; Filename: "{app}\AMCore.Desktop.exe"
[Run]
Filename: "{app}\AMCore.Desktop.exe"; Description: "AMCore starten"; Flags: postinstall nowait skipifsilent
Filename: "{app}\AMCore.Desktop.exe"; Flags: nowait runasoriginaluser; Check: RelaunchRequested
[Code]
function RelaunchRequested: Boolean;
begin
  Result := ExpandConstant('{param:Relaunch|0}') = '1';
end;
