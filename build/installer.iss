; Builds Balancer-Setup.exe. Run build/build-installer.ps1, which publishes both programs first.
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#define Artifacts "..\artifacts"

[Setup]
AppId={{7C0B6B7E-3B0E-4C0E-9C55-0B6B2C6E1F4A}
AppName=Balancer
AppVersion={#AppVersion}
AppPublisher=Artur Sharafutdinov
AppPublisherURL=https://github.com/ArturSharafutdinov/balancer
AppSupportURL=https://github.com/ArturSharafutdinov/balancer/issues
; For the current user only, so no administrator rights are needed.
PrivilegesRequired=lowest
DefaultDirName={autopf}\Balancer
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
ShowLanguageDialog=yes
WizardStyle=modern dynamic
SetupIconFile=..\src\Balancer.App\Assets\balancer.ico
UninstallDisplayIcon={app}\Balancer.exe
UninstallDisplayName=Balancer
OutputDir={#Artifacts}\installer
OutputBaseFilename=Balancer-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
en.Preparing=Preparing first start...
ru.Preparing=Подготовка к первому запуску...
en.DeleteData=Delete play time statistics and settings too?
ru.DeleteData=Удалить также статистику игрового времени и настройки?
en.AgentIsRunning=Balancer could not be stopped. Restart Windows and try again.
ru.AgentIsRunning=Не удалось остановить Balancer. Перезагрузи Windows и попробуй ещё раз.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[InstallDelete]
; Files of the previous version that the new one may no longer have.
Type: filesandordirs; Name: "{app}\agent"

[Files]
Source: "{#Artifacts}\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
; The agent has its own folder, so the two programs never share libraries.
Source: "{#Artifacts}\agent\*"; DestDir: "{app}\agent"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Balancer"; Filename: "{app}\Balancer.exe"
Name: "{autodesktop}\Balancer"; Filename: "{app}\Balancer.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Balancer"; ValueData: """{app}\agent\Balancer.Agent.exe"""; Flags: uninsdeletevalue

[Run]
; Windows checks new files when they are first loaded. This moves the wait from the first start to the installation.
Filename: "{app}\Balancer.exe"; Parameters: "--prepare"; StatusMsg: "{cm:Preparing}"; Flags: runhidden
Filename: "{app}\agent\Balancer.Agent.exe"; Flags: nowait
Filename: "{app}\Balancer.exe"; Description: "{cm:LaunchProgram,Balancer}"; Flags: nowait postinstall skipifsilent

[Code]
function StopAgent: Boolean;
var
  Agent: String;
  Code: Integer;
begin
  Agent := ExpandConstant('{app}\agent\Balancer.Agent.exe');
  Result := not FileExists(Agent) or (Exec(Agent, '--stop', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if not StopAgent then
    Result := CustomMessage('AgentIsRunning');
end;

{ The app starts in the language chosen for the installation. An existing choice is kept. }
procedure CurStepChanged(CurStep: TSetupStep);
var
  Folder: String;
begin
  Folder := ExpandConstant('{localappdata}\Balancer');
  if (CurStep = ssPostInstall) and not FileExists(Folder + '\app.json') and ForceDirectories(Folder) then
    SaveStringToFile(Folder + '\app.json', '{ "language": "' + ActiveLanguage + '" }', False);
end;

function InitializeUninstall: Boolean;
begin
  Result := StopAgent;
  if not Result then
    SuppressibleMsgBox(CustomMessage('AgentIsRunning'), mbError, MB_OK, IDOK);
end;

{ Statistics are kept unless the user agrees to delete them. A silent uninstall always keeps them. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and DirExists(ExpandConstant('{localappdata}\Balancer'))
    and (SuppressibleMsgBox(CustomMessage('DeleteData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES) then
    DelTree(ExpandConstant('{localappdata}\Balancer'), True, True, True);
end;
