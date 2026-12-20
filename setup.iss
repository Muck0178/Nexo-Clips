#define AppVersion GetEnv("NEXO_APP_VERSION")
#define DistributionVersion GetEnv("NEXO_VERSION")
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
OutputBaseFilename=NexoClips-Setup-{#DistributionVersion}-win-x64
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
Filename: "{app}\NexoClips.exe"; Parameters: "{code:LaunchArgs}"; Description: "{cm:LaunchProgram,Nexo Clips}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\NexoClips.exe"; Parameters: "--updated={#AppVersion}"; Flags: nowait; Check: AutoUpdate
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
var
  Upgrade: Boolean;
  Phase: TNewStaticText;
  Track, Fill: TPanel;

function LaunchArgs(Param: String): String;
begin
  Result := '';
  if Upgrade then Result := '--updated={#AppVersion}';
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  OldVersion: String;
begin
  Result := '';
  Upgrade := GetVersionNumbersString(ExpandConstant('{app}\NexoClips.exe'), OldVersion)
    and (OldVersion <> '{#AppVersion}.0') and (OldVersion <> '{#AppVersion}');
end;

{ Older clients request /SILENT. Use a compact Nexo progress view in place of the wizard. }
function StatusText(Y, H, Size: Integer; Text: String; Ink: TColor): TNewStaticText;
begin
  Result := TNewStaticText.Create(WizardForm);
  Result.Parent := WizardForm;
  Result.AutoSize := False;
  Result.SetBounds(ScaleX(24), ScaleY(Y), ScaleX(412), ScaleY(H));
  Result.Font.Name := 'Segoe UI';
  Result.Font.Size := Size;
  Result.Font.Color := Ink;
  Result.Caption := Text;
end;

procedure UpdateView;
var
  Header: TNewStaticText;
begin
  WizardForm.Caption := 'Nexo Clips';
  WizardForm.Color := $232120;
  WizardForm.OuterNotebook.Visible := False;
  WizardForm.Bevel.Visible := False;
  WizardForm.CancelButton.Visible := False;
  WizardForm.ClientWidth := ScaleX(460);
  WizardForm.ClientHeight := ScaleY(134);
  Header := StatusText(18, 24, 10, 'NEXO CLIPS     /     {#AppVersion}', $49B4F3);
  Header.Font.Style := [fsBold];
  Phase := StatusText(50, 34, 13, 'Nexo Clips', $EFEFEF);
  Track := TPanel.Create(WizardForm);
  Track.Parent := WizardForm;
  Track.SetBounds(ScaleX(24), ScaleY(96), ScaleX(412), ScaleY(6));
  Track.BevelOuter := bvNone;
  Track.Color := $464341;
  Fill := TPanel.Create(Track);
  Fill.Parent := Track;
  Fill.SetBounds(0, 0, 0, Track.Height);
  Fill.BevelOuter := bvNone;
  Fill.Color := $49B4F3;
  Fill.Width := 0;
end;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
var
  Percent: Integer;
begin
  if (Phase = nil) or (MaxProgress <= 0) then Exit;
  Percent := Round(100.0 * CurProgress / MaxProgress);
  Fill.Width := Track.Width * Percent div 100;
  if ExpandConstant('{param:NEXOLANG|auto}') = 'es' then
    Phase.Caption := 'Instalando actualización…  ' + IntToStr(Percent) + '%'
  else
    Phase.Caption := 'Installing update…  ' + IntToStr(Percent) + '%';
end;

procedure InitializeWizard();
var
  I: Integer;
begin
  if AutoUpdate() then begin
    UpdateView;
    for I := 1 to 50 do begin
      if not CheckForMutexes('Local\NexoClipsDesktop') then Break;
      Sleep(200);
    end;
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
