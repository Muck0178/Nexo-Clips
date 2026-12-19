#define AppVersion GetEnv("NEXO_VERSION")
[Setup]
AppId={{E03265CC-2369-4133-8AD7-969275B60FA4}
AppName=Nexo Clips
AppVersion={#AppVersion}
AppPublisher=Muck
AppPublisherURL=https://github.com/Muck0178/Nexo-Clips
DefaultDirName={localappdata}\Programs\Nexo Clips
DefaultGroupName=Nexo Clips
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
DisableWelcomePage=no
WizardStyle=modern
SetupIconFile=Nexo.ico
UninstallDisplayIcon={app}\NexoClips.exe
OutputDir=dist
OutputBaseFilename=NexoClips-Setup-{#AppVersion}-win-x64
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
MinVersion=10.0
[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos"
[Files]
Source: "obj\installer\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autoprograms}\Nexo Clips"; Filename: "{app}\NexoClips.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Nexo Clips"; Filename: "{app}\NexoClips.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\NexoClips.exe"; Parameters: "--prepare-player"; StatusMsg: "Preparando el reproductor de video…"; Flags: runhidden waituntilterminated
Filename: "{app}\NexoClips.exe"; Description: "Abrir Nexo Clips"; Flags: nowait postinstall skipifsilent
[UninstallDelete]
Type: files; Name: "{app}\libvlc\win-x64\plugins\plugins.dat"
[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
begin
  if CurUninstallStep = usUninstall then
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'NexoClips', Command) then
      if CompareText(Command, '"' + ExpandConstant('{app}\NexoClips.exe') + '"') = 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'NexoClips');
end;
