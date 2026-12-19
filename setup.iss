#define AppVersion GetEnv("NEXO_VERSION")
[Setup]
AppId={{E03265CC-2369-4133-8AD7-969275B60FA4}
AppName=Nexo Clips
AppVersion={#AppVersion}
AppPublisher=Muck
AppPublisherURL=https://github.com/Muck0178/Nexo-Clips
DefaultDirName={code:DefaultFolder}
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
LanguageDetectionMethod=none
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
[CustomMessages]
english.Prepare=Preparing video player…
spanish.Prepare=Preparando el reproductor de video…
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
[Files]
Source: "obj\installer\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autoprograms}\Nexo Clips"; Filename: "{app}\NexoClips.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Nexo Clips"; Filename: "{app}\NexoClips.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\NexoClips.exe"; Parameters: "--prepare-player"; StatusMsg: "{cm:Prepare}"; Flags: runhidden waituntilterminated
Filename: "{app}\NexoClips.exe"; Description: "{cm:LaunchProgram,Nexo Clips}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\NexoClips.exe"; Flags: nowait; Check: AutoUpdate
[UninstallDelete]
Type: files; Name: "{app}\libvlc\win-x64\plugins\plugins.dat"
[Code]
function GetVideosFolder(hwnd: Integer; csidl: Integer; token: Integer; flags: Integer; path: String): Integer;
  external 'SHGetFolderPathW@shell32.dll stdcall';
function DefaultFolder(Param: String): String;
var
  Folder: String;
begin
  SetLength(Folder, 260);
  if GetVideosFolder(0, 14, 0, 0, Folder) = 0 then
    Folder := Copy(Folder, 1, Pos(#0, Folder)-1)
  else
    Folder := ExpandConstant('{%USERPROFILE}\Videos');
  Result := AddBackslash(Folder) + 'Nexo Clips\Programa';
end;
function AutoUpdate(): Boolean;
begin
  Result := ExpandConstant('{param:NEXOUPDATE|0}') = '1';
end;
procedure InitializeWizard();
var
  I: Integer;
begin
  if AutoUpdate() then
    for I := 1 to 50 do begin
      if not CheckForMutexes('Local\NexoClipsDesktop') then Break;
      Sleep(200);
    end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
begin
  if CurUninstallStep = usUninstall then
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'NexoClips', Command) then
      if CompareText(Command, '"' + ExpandConstant('{app}\NexoClips.exe') + '"') = 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'NexoClips');
end;
