#ifndef AppVersion
  #define AppVersion "1.5.47"
#endif
#ifndef BuildRoot
  #define BuildRoot "..\EXE_Publish"
#endif

#define AppName "Rotation One"
#define Publisher "Rotation One"

[Setup]
AppId={{A8BA2D6E-0B7C-4E2F-94AC-0C0F0B4E98F1}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#Publisher}
DefaultDirName={code:GetDefaultInstallDir}
DefaultGroupName=Rotation One
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
InfoBeforeFile=BOOTSTRAP_{#AppVersion}.txt
SetupIconFile=..\Assets\RotationOne.ico
OutputBaseFilename=RotationOne_Setup_{#AppVersion}
VersionInfoVersion={#AppVersion}
VersionInfoProductVersion={#AppVersion}
VersionInfoProductName=Rotation One
VersionInfoCompany=Rotation One
VersionInfoDescription=Rotation One full installer
UsePreviousAppDir=yes
DisableDirPage=no
CloseApplications=yes
RestartApplications=no
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\Client\RotationOne.exe

[Types]
Name: "client"; Description: "Werkstation / Rotation One Client"
Name: "server"; Description: "Rotation One Server + Server Client"
Name: "full"; Description: "Volledig: Client + Server"; Flags: iscustom

[Components]
Name: "client"; Description: "Rotation One Client"; Types: client full
Name: "server"; Description: "Rotation One Server + Server Client + Console"; Types: server full

[Files]
Source: "{#BuildRoot}\Client\*"; DestDir: "{app}\Client"; Flags: ignoreversion recursesubdirs createallsubdirs; Components: client
Source: "{#BuildRoot}\Server\*"; DestDir: "{app}\Server"; Flags: ignoreversion recursesubdirs createallsubdirs; Components: server; Excludes: "serverconfig.json"
Source: "{#BuildRoot}\Server\serverconfig.json"; DestDir: "{app}\Server"; Flags: onlyifdoesntexist; Components: server; Check: ShouldInstallDefaultServerConfig
Source: "Tools\ROLLBACK_LAST_CLIENT_UPDATE.ps1"; DestDir: "{app}\Tools"; Flags: ignoreversion
Source: "Tools\ROLLBACK_LAST_CLIENT_UPDATE.cmd"; DestDir: "{app}\Tools"; Flags: ignoreversion
Source: "Tools\ROLLBACK_LAST_SERVER_UPDATE.ps1"; DestDir: "{app}\Tools"; Flags: ignoreversion; Components: server
Source: "Tools\ROLLBACK_LAST_SERVER_UPDATE.cmd"; DestDir: "{app}\Tools"; Flags: ignoreversion; Components: server
Source: "Tools\IMPORT_OLD_SETTINGS.ps1"; DestDir: "{app}\Tools"; Flags: ignoreversion

[Registry]
Root: HKLM64; Subkey: "Software\RotationOne"; ValueType: string; ValueName: "InstallPath"; ValueData: "{app}"
Root: HKLM64; Subkey: "Software\RotationOne"; ValueType: string; ValueName: "Version"; ValueData: "{#AppVersion}"
Root: HKLM64; Subkey: "Software\RotationOne"; ValueType: string; ValueName: "ServerVersion"; ValueData: "{#AppVersion}"; Components: server

[Icons]
Name: "{group}\Rotation One"; Filename: "{app}\Client\RotationOne.exe"; Components: client
Name: "{autodesktop}\Rotation One"; Filename: "{app}\Client\RotationOne.exe"; Tasks: desktopicon; Components: client
Name: "{group}\Rotation One Server Client"; Filename: "{app}\Server\ServerClient\RotationOne.ServerClient.exe"; Components: server
Name: "{group}\Rotation One Server"; Filename: "{app}\Server\RotationOne.Server.exe"; Components: server
Name: "{group}\Rotation One Server Console"; Filename: "{app}\Server\Console\RotationOne.ServerConsole.exe"; Components: server

[Tasks]
Name: "desktopicon"; Description: "Bureaublad-snelkoppeling voor Rotation One maken"; Components: client

[Run]
Filename: "{app}\Client\RotationOne.exe"; Description: "Rotation One starten"; Flags: nowait postinstall skipifsilent runasoriginaluser; Components: client

[Code]
var
  ImportModePage: TInputOptionWizardPage;
  ImportFolderPage: TInputDirWizardPage;
  ImportItemsPage: TInputOptionWizardPage;
  DetectedOldInstallPath: String;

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
  if DetectedOldInstallPath = '' then
    DetectedOldInstallPath := DetectExistingInstallPath();

  if DetectedOldInstallPath <> '' then
    Result := DetectedOldInstallPath
  else
    Result := ExpandConstant('{autopf}\Rotation One');
end;

function LooksLikeRotationOneFolder(const Folder: String): Boolean;
var
  P: String;
begin
  P := TrimTrailingBackslash(Folder);
  Result :=
    FileExists(P + '\Client\RotationOne.exe') or
    FileExists(P + '\Server\RotationOne.Server.exe') or
    FileExists(P + '\Server\serverconfig.json') or
    DirExists(P + '\ServerData') or
    DirExists(P + '\Data') or
    DirExists(P + '\Projects');
end;

function OldServerConfigPath(): String;
var
  P: String;
begin
  Result := '';
  if ImportFolderPage = nil then exit;
  P := TrimTrailingBackslash(ImportFolderPage.Values[0]);
  if FileExists(P + '\Server\serverconfig.json') then
    Result := P + '\Server\serverconfig.json'
  else if FileExists(P + '\serverconfig.json') then
    Result := P + '\serverconfig.json';
end;

function ImportRequested(): Boolean;
begin
  Result := (ImportModePage <> nil) and ImportModePage.Values[1];
end;

function ShouldInstallDefaultServerConfig(): Boolean;
begin
  { Alleen de standaardconfig overslaan wanneer de gebruiker werkelijk een bestaande
    serverconfig wil importeren. Een reeds aanwezige doelconfig blijft sowieso behouden
    door onlyifdoesntexist. }
  Result := not (ImportRequested() and
                 (ImportItemsPage <> nil) and ImportItemsPage.Values[0] and
                 (OldServerConfigPath() <> ''));
end;

procedure InitializeWizard();
begin
  DetectedOldInstallPath := DetectExistingInstallPath();

  ImportModePage := CreateInputOptionPage(
    wpSelectDir,
    'Bestaande Rotation One-instellingen',
    'Wil je instellingen uit een oudere installatie overnemen?',
    'Dit is optioneel. Op dezelfde Windows-pc blijven de lokale clientprofielen in %LOCALAPPDATA% automatisch behouden.',
    True, False);
  ImportModePage.Add('Nee, geen aparte import uitvoeren (bestaande gegevens in de gekozen doelmap blijven behouden)');
  ImportModePage.Add('Ja, instellingen uit een andere/oude Rotation One-map importeren');
  ImportModePage.Values[0] := True;
  ImportModePage.Values[1] := False;

  ImportFolderPage := CreateInputDirPage(
    ImportModePage.ID,
    'Oude Rotation One-map kiezen',
    'Selecteer de hoofdmap van de vorige installatie',
    'Kies de map waarin bijvoorbeeld Client, Server, ServerData, Data of Projects staat. De bron wordt alleen gelezen.',
    False, '');
  ImportFolderPage.Add('Oude installatiemap:');
  if DetectedOldInstallPath <> '' then
    ImportFolderPage.Values[0] := DetectedOldInstallPath
  else
    ImportFolderPage.Values[0] := 'C:\Rotation One';

  ImportItemsPage := CreateInputOptionPage(
    ImportFolderPage.ID,
    'Wat wil je importeren?',
    'Kies welke bestaande gegevens Rotation One veilig mag overnemen',
    'Bestaande bestanden in de nieuwe doelmap worden niet stilzwijgend overschreven.',
    False, False);
  ImportItemsPage.Add('Serverinstellingen (serverconfig.json, inclusief API-/integratie-instellingen)');
  ImportItemsPage.Add('ServerData (gebruikers en overige centrale serverdata)');
  ImportItemsPage.Add('Project-/datamappen in de oude installatiemap (Data, Projects, Templates, Presets, Traffic)');
  ImportItemsPage.Values[0] := True;
  ImportItemsPage.Values[1] := True;
  ImportItemsPage.Values[2] := False;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := False;
  if (ImportFolderPage <> nil) and (PageID = ImportFolderPage.ID) then
    Result := not ImportRequested()
  else if (ImportItemsPage <> nil) and (PageID = ImportItemsPage.ID) then
    Result := not ImportRequested();
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  SourcePath, TargetPath: String;
begin
  Result := True;

  if (ImportFolderPage <> nil) and (CurPageID = ImportFolderPage.ID) and ImportRequested() then
  begin
    SourcePath := TrimTrailingBackslash(ImportFolderPage.Values[0]);
    if not DirExists(SourcePath) then
    begin
      MsgBox('De gekozen oude installatiemap bestaat niet.', mbError, MB_OK);
      Result := False;
      exit;
    end;

    if not LooksLikeRotationOneFolder(SourcePath) then
    begin
      MsgBox(
        'In deze map herken ik geen Rotation One-installatie of -data.' + #13#10 + #13#10 +
        'Kies de hoofdmap waarin bijvoorbeeld Client, Server, ServerData, Data of Projects staat.',
        mbError, MB_OK);
      Result := False;
      exit;
    end;

    TargetPath := TrimTrailingBackslash(WizardDirValue());
    if Lowercase(SourcePath) = Lowercase(TargetPath) then
    begin
      MsgBox(
        'De oude en nieuwe installatiemap zijn dezelfde.' + #13#10 + #13#10 +
        'Dat is prima voor een update over de bestaande installatie. Een aparte import is dan meestal niet nodig; bestaande instellingen en data blijven staan.',
        mbInformation, MB_OK);
    end;
  end;
end;

procedure RunSettingsImport();
var
  ScriptPath, Params, SourcePath: String;
  ResultCode: Integer;
  ImportConfig, ImportServerData, ImportProjectData: Integer;
begin
  if not ImportRequested() then exit;

  SourcePath := TrimTrailingBackslash(ImportFolderPage.Values[0]);
  if Lowercase(SourcePath) = Lowercase(TrimTrailingBackslash(ExpandConstant('{app}'))) then
  begin
    Log('Settings import overgeslagen: bron- en doelmap zijn gelijk.');
    exit;
  end;

  if ImportItemsPage.Values[0] then ImportConfig := 1 else ImportConfig := 0;
  if ImportItemsPage.Values[1] then ImportServerData := 1 else ImportServerData := 0;
  if ImportItemsPage.Values[2] then ImportProjectData := 1 else ImportProjectData := 0;

  { Een client-only installatie krijgt geen losse serverconfig/ServerData aangemaakt. }
  if not WizardIsComponentSelected('server') then
  begin
    ImportConfig := 0;
    ImportServerData := 0;
  end;

  ScriptPath := ExpandConstant('{app}\Tools\IMPORT_OLD_SETTINGS.ps1');
  if not FileExists(ScriptPath) then
  begin
    MsgBox('De importtool ontbreekt. De installatie zelf is voltooid, maar de oude instellingen zijn niet geïmporteerd.', mbError, MB_OK);
    exit;
  end;

  Params := '-NoProfile -ExecutionPolicy Bypass -File "' + ScriptPath + '"' +
            ' -OldInstallPath "' + SourcePath + '"' +
            ' -NewInstallPath "' + ExpandConstant('{app}') + '"' +
            ' -ImportServerConfig ' + IntToStr(ImportConfig) +
            ' -ImportServerData ' + IntToStr(ImportServerData) +
            ' -ImportProjectData ' + IntToStr(ImportProjectData);

  if not Exec(
    ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    MsgBox('De installatie is voltooid, maar de instellingenimport kon niet worden gestart.', mbError, MB_OK);
    exit;
  end;

  if ResultCode <> 0 then
    MsgBox(
      'Rotation One is geïnstalleerd, maar de instellingenimport meldde een fout (code ' + IntToStr(ResultCode) + ').' + #13#10 +
      'Bekijk de map MigrationLogs in de gekozen Rotation One-installatiemap.',
      mbError, MB_OK);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    RunSettingsImport();
end;
