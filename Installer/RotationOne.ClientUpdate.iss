#ifndef AppVersion
  #define AppVersion "1.5.47"
#endif
#ifndef UpdateRoot
  #define UpdateRoot "..\UPDATE_Stage\ClientUpdate"
#endif

[Setup]
AppId={{A8BA2D6E-0B7C-4E2F-94AC-0C0F0B4E98F1}
AppName=Rotation One Update
AppVerName=Rotation One Update {#AppVersion}
AppPublisher=Rotation One
DefaultDirName={code:GetDefaultInstallDir}
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\Assets\RotationOne.ico
OutputBaseFilename=RotationOne_Update_{#AppVersion}
VersionInfoVersion={#AppVersion}
VersionInfoProductVersion={#AppVersion}
VersionInfoProductName=Rotation One
VersionInfoCompany=Rotation One
VersionInfoDescription=Rotation One client update
DisableDirPage=no
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no
Uninstallable=no
CreateUninstallRegKey=no

[Files]
Source: "{#UpdateRoot}\Client\*"; DestDir: "{app}\Client"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: ClientInstalled
Source: "{#UpdateRoot}\ServerClient\*"; DestDir: "{app}\Server\ServerClient"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: ServerClientInstalled
Source: "Tools\ROLLBACK_LAST_CLIENT_UPDATE.ps1"; DestDir: "{app}\Tools"; Flags: ignoreversion
Source: "Tools\ROLLBACK_LAST_CLIENT_UPDATE.cmd"; DestDir: "{app}\Tools"; Flags: ignoreversion

[Registry]
Root: HKLM64; Subkey: "Software\RotationOne"; ValueType: string; ValueName: "InstallPath"; ValueData: "{app}"
Root: HKLM64; Subkey: "Software\RotationOne"; ValueType: string; ValueName: "Version"; ValueData: "{#AppVersion}"

[Run]
Filename: "{app}\Client\RotationOne.exe"; Flags: nowait runasoriginaluser; Check: RestartRemoteClient
Filename: "{app}\Server\ServerClient\RotationOne.ServerClient.exe"; Flags: nowait runasoriginaluser; Check: RestartServerClient

[Code]
function TrimTrailingBackslash(const Value: String): String;
begin
  Result := Value;
  while (Length(Result) > 3) and (Result[Length(Result)] = '\') do
    Delete(Result, Length(Result), 1);
end;

function DetectExistingInstallPath(): String;
var
  Candidate: String;
begin
  Result := '';
  if RegQueryStringValue(HKLM64, 'Software\RotationOne', 'InstallPath', Candidate) then
  begin
    Candidate := TrimTrailingBackslash(Candidate);
    if DirExists(Candidate) then
    begin
      Result := Candidate;
      exit;
    end;
  end;

  Candidate := 'C:\Rotation One';
  if DirExists(Candidate) then
  begin
    Result := Candidate;
    exit;
  end;

  Candidate := 'C:\RotationOne';
  if DirExists(Candidate) then
  begin
    Result := Candidate;
    exit;
  end;

  Candidate := ExpandConstant('{autopf}\Rotation One');
  if DirExists(Candidate) then
    Result := Candidate;
end;

function GetDefaultInstallDir(Param: String): String;
begin
  Result := DetectExistingInstallPath();
  if Result = '' then
    Result := ExpandConstant('{autopf}\Rotation One');
end;

function ClientInstalled(): Boolean;
begin
  Result := DirExists(ExpandConstant('{app}\Client'));
end;

function ServerClientInstalled(): Boolean;
begin
  Result := DirExists(ExpandConstant('{app}\Server\ServerClient'));
end;

function LooksLikeUpdateTarget(const Folder: String): Boolean;
var
  P: String;
begin
  P := TrimTrailingBackslash(Folder);
  Result :=
    FileExists(P + '\Client\RotationOne.exe') or
    FileExists(P + '\Server\ServerClient\RotationOne.ServerClient.exe');
end;

function RequestedClientKind(): String;
begin
  Result := Lowercase(ExpandConstant('{param:CLIENTKIND|client}'));
end;

function RestartRemoteClient(): Boolean;
begin
  Result := (RequestedClientKind() = 'client') and FileExists(ExpandConstant('{app}\Client\RotationOne.exe'));
end;

function RestartServerClient(): Boolean;
begin
  Result := (RequestedClientKind() = 'server-client') and FileExists(ExpandConstant('{app}\Server\ServerClient\RotationOne.ServerClient.exe'));
end;

function InstalledVersion(): String;
begin
  if not RegQueryStringValue(HKLM64, 'Software\RotationOne', 'Version', Result) then
    Result := 'unknown';
end;

function InitializeSetup(): Boolean;
var
  InstallPath: String;
begin
  Result := True;
  if not RegQueryStringValue(HKLM64, 'Software\RotationOne', 'InstallPath', InstallPath) then
    MsgBox(
      'Er staat geen geregistreerde Rotation One-installatiemap in Windows.' + #13#10 + #13#10 +
      'Je kunt in de volgende stap zelf de bestaande Rotation One-hoofdmap kiezen. De updater controleert de map vóór hij bestanden vervangt.',
      mbInformation, MB_OK);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = wpSelectDir then
  begin
    if not LooksLikeUpdateTarget(WizardDirValue()) then
    begin
      MsgBox(
        'Dit lijkt geen bestaande Rotation One Client-installatie.' + #13#10 + #13#10 +
        'Kies de Rotation One-hoofdmap waarin Client en/of Server\ServerClient staat.' + #13#10 +
        'Er wordt niets bijgewerkt zolang de juiste map niet is gekozen.',
        mbError, MB_OK);
      Result := False;
    end;
  end;
end;

function BackupFolder(const SourceDir, DestinationDir: String): String;
var Params: String; ResultCode: Integer;
begin
  Result := '';
  if not DirExists(SourceDir) then exit;
  ForceDirectories(DestinationDir);
  Params := '"' + SourceDir + '" "' + DestinationDir + '" /E /COPY:DAT /DCOPY:T /R:1 /W:1 /XJ';
  if not Exec(ExpandConstant('{sys}\robocopy.exe'), Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Result := 'De programmabackup kon niet worden gestart.'
  else if ResultCode >= 8 then
    Result := 'De programmabackup is mislukt (Robocopy-code ' + IntToStr(ResultCode) + ').';
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var BackupRoot: String;
begin
  Result := '';
  BackupRoot := ExpandConstant('{commonappdata}\RotationOne\Updates\ClientBackups\') + InstalledVersion();

  if ClientInstalled() then
  begin
    Result := BackupFolder(ExpandConstant('{app}\Client'), BackupRoot + '\Client');
    if Result <> '' then exit;
  end;

  if ServerClientInstalled() then
  begin
    Result := BackupFolder(ExpandConstant('{app}\Server\ServerClient'), BackupRoot + '\ServerClient');
    if Result <> '' then exit;
  end;
end;
