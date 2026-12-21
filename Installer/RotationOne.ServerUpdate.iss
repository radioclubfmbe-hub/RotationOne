#ifndef AppVersion
  #define AppVersion "1.5.47"
#endif
#ifndef UpdateRoot
  #define UpdateRoot "..\UPDATE_Stage\ServerUpdate"
#endif

[Setup]
AppId={{A8BA2D6E-0B7C-4E2F-94AC-0C0F0B4E98F1}
AppName=Rotation One Server Update
AppVerName=Rotation One Server Update {#AppVersion}
AppPublisher=Rotation One
DefaultDirName={code:GetDefaultInstallDir}
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\Assets\RotationOne.ico
OutputBaseFilename=RotationOne_Server_Update_{#AppVersion}
VersionInfoVersion={#AppVersion}
VersionInfoProductVersion={#AppVersion}
VersionInfoProductName=Rotation One
VersionInfoCompany=Rotation One
VersionInfoDescription=Rotation One server update
DisableDirPage=no
DisableProgramGroupPage=yes
CloseApplications=no
RestartApplications=no
Uninstallable=no
CreateUninstallRegKey=no

[Files]
Source: "{#UpdateRoot}\*"; DestDir: "{app}\Server"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "Tools\ROLLBACK_LAST_SERVER_UPDATE.ps1"; DestDir: "{app}\Tools"; Flags: ignoreversion
Source: "Tools\ROLLBACK_LAST_SERVER_UPDATE.cmd"; DestDir: "{app}\Tools"; Flags: ignoreversion

[Registry]
Root: HKLM64; Subkey: "Software\RotationOne"; ValueType: string; ValueName: "InstallPath"; ValueData: "{app}"
Root: HKLM64; Subkey: "Software\RotationOne"; ValueType: string; ValueName: "ServerVersion"; ValueData: "{#AppVersion}"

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
  if FileExists(Candidate + '\Server\RotationOne.Server.exe') then
  begin
    Result := Candidate;
    exit;
  end;

  Candidate := 'C:\RotationOne';
  if FileExists(Candidate + '\Server\RotationOne.Server.exe') then
  begin
    Result := Candidate;
    exit;
  end;

  Candidate := ExpandConstant('{autopf}\Rotation One');
  if FileExists(Candidate + '\Server\RotationOne.Server.exe') then
    Result := Candidate;
end;

function GetDefaultInstallDir(Param: String): String;
begin
  Result := DetectExistingInstallPath();
  if Result = '' then
    Result := ExpandConstant('{autopf}\Rotation One');
end;

function LooksLikeServerUpdateTarget(const Folder: String): Boolean;
var
  P: String;
begin
  P := TrimTrailingBackslash(Folder);
  Result := FileExists(P + '\Server\RotationOne.Server.exe');
end;

function InstalledServerVersion(): String;
begin
  if not RegQueryStringValue(HKLM64, 'Software\RotationOne', 'ServerVersion', Result) then
    if not RegQueryStringValue(HKLM64, 'Software\RotationOne', 'Version', Result) then
      Result := 'unknown';
end;

function InitializeSetup(): Boolean;
var InstallPath: String;
begin
  Result := True;
  if not RegQueryStringValue(HKLM64, 'Software\RotationOne', 'InstallPath', InstallPath) then
    MsgBox(
      'Er staat geen geregistreerde Rotation One-installatiemap in Windows.' + #13#10 + #13#10 +
      'Je kunt in de volgende stap zelf de bestaande Rotation One-hoofdmap kiezen. De serverupdater controleert de map vóór hij bestanden vervangt.',
      mbInformation, MB_OK);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = wpSelectDir then
  begin
    if not LooksLikeServerUpdateTarget(WizardDirValue()) then
    begin
      MsgBox(
        'In deze map is geen bestaande Rotation One Server gevonden.' + #13#10 + #13#10 +
        'Kies de Rotation One-hoofdmap waarin Server\RotationOne.Server.exe staat.' + #13#10 +
        'De updater overschrijft niets zolang de juiste map niet is gekozen.',
        mbError, MB_OK);
      Result := False;
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var BackupDir, Params: String; ResultCode: Integer;
begin
  Result := '';
  { Serverupdate wordt bewust niet geforceerd gesloten: waarschuw clients via Web > Updates,
    stop daarna RotationOne.Server gecontroleerd en start pas dan deze installer. }
  if FileExists(ExpandConstant('{app}\Server\RotationOne.Server.exe')) then
  begin
    BackupDir := ExpandConstant('{commonappdata}\RotationOne\Updates\ServerBackups\') + InstalledServerVersion();
    ForceDirectories(BackupDir);
    Params := '"' + ExpandConstant('{app}\Server') + '" "' + BackupDir + '" /E /COPY:DAT /DCOPY:T /R:1 /W:1 /XJ ' +
              '/XD "ServerData" "Data" "Music" "Projects" "Backups" "Logs" "Updates" "ServerClient" ' +
              '/XF "serverconfig.json" "appsettings*.json" "*.vmp" "*.mldb" "*.db" "*.sqlite" "*.lic" "*.key"';
    if not Exec(ExpandConstant('{sys}\robocopy.exe'), Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
      Result := 'Serverbackup kon niet worden gestart.'
    else if ResultCode >= 8 then
      Result := 'Serverbackup mislukt (Robocopy-code ' + IntToStr(ResultCode) + ').';
  end;
end;
