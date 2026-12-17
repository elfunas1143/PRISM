; Instalador de PRISM (F12-08). Por usuario y sin administrador: el programa y sus datos (carpeta data,
; junto al ejecutable) quedan en %LOCALAPPDATA%\Programs\PRISM. Actualizar conserva los datos; desinstalar
; pregunta si se borran (en silencio se conservan, salvo con /DELETEDATA). Se compila con scripts/Installer.ps1.
#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef Portable
  #error Falta /DPortable=<carpeta del portable>
#endif
#ifndef OutputFolder
  #define OutputFolder "."
#endif

[Setup]
AppId={{6E2F5A71-4C1B-4E0B-9B57-3C8D2A51F0E4}
AppName=PRISM
AppVersion={#AppVersion}
AppVerName=PRISM {#AppVersion}
AppPublisher=PRISM
SetupIconFile=..\src\ProjectLauncher\Branding\prism.ico
DefaultDirName={autopf}\PRISM
DefaultGroupName=PRISM
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
OutputDir={#OutputFolder}
OutputBaseFilename=PRISM-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
UninstallDisplayIcon={app}\PRISM.exe
UninstallDisplayName=PRISM
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
spanish.DesktopShortcut=Crear un acceso directo en el escritorio
english.DesktopShortcut=Create a desktop shortcut
spanish.ConsoleShortcut=Crear un acceso directo para iniciar en modo consola
english.ConsoleShortcut=Create a shortcut that starts in console mode
spanish.ConsoleName=PRISM (modo consola)
english.ConsoleName=PRISM (console mode)
spanish.Notices=Avisos de terceros
english.Notices=Third-party notices
spanish.DeleteDataQuestion=¿Quieres borrar también tus datos de PRISM (perfiles, biblioteca, música, recursos y respaldos)?%n%nSi eliges No, se conservan en %1 y la próxima instalación los usará.
english.DeleteDataQuestion=Do you also want to delete your PRISM data (profiles, library, music, resources and backups)?%n%nIf you choose No, it is kept in %1 and the next installation will use it.

[Tasks]
Name: "desktop"; Description: "{cm:DesktopShortcut}"; Flags: unchecked
Name: "console"; Description: "{cm:ConsoleShortcut}"; Flags: unchecked

[Files]
Source: "{#Portable}\*"; DestDir: "{app}"; Excludes: "*.log,\data\*,\backups\*"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\PRISM"; Filename: "{app}\PRISM.exe"; WorkingDir: "{app}"
Name: "{autoprograms}\{cm:ConsoleName}"; Filename: "{app}\PRISM.exe"; Parameters: "-- --console"; WorkingDir: "{app}"; Tasks: console
Name: "{autodesktop}\PRISM"; Filename: "{app}\PRISM.exe"; WorkingDir: "{app}"; Tasks: desktop

[Run]
Filename: "{app}\PRISM.exe"; Description: "{cm:LaunchProgram,PRISM}"; Flags: nowait postinstall skipifsilent

[INI]
; R2: marks this copy as installed, so it keeps its data in the user's local application data, not next to the program.
Filename: "{app}\project-launcher-install.ini"; Section: "Install"; Key: "Data"; String: "localappdata"

[UninstallDelete]
; The marker is written by [INI], not copied by [Files], so the uninstaller would leave it behind.
Type: files; Name: "{app}\project-launcher-install.ini"

[Code]
{ The data of the installed program (R2): %LOCALAPPDATA%\PRISM. The installer test redirects it with
  PROJECT_LAUNCHER_LOCALAPPDATA so it never touches the user's real data. }
function DataHome(): String;
begin
  Result := GetEnv('PROJECT_LAUNCHER_LOCALAPPDATA');
  if Result = '' then
    Result := ExpandConstant('{localappdata}');
  Result := AddBackslash(Result) + 'PRISM';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DeleteData: Boolean;
  HasData: Boolean;
begin
  if CurUninstallStep <> usPostUninstall then
    exit;
  DeleteData := Pos('/DELETEDATA', Uppercase(GetCmdTail)) > 0;
  { Installations before R2 kept the data next to the program; the program keeps that copy after moving it. }
  HasData := DirExists(DataHome() + '\data') or DirExists(ExpandConstant('{app}\data'));
  if not DeleteData and not UninstallSilent and HasData then
    DeleteData := SuppressibleMsgBox(FmtMessage(CustomMessage('DeleteDataQuestion'), [DataHome()]),
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES;
  if DeleteData then
  begin
    DelTree(DataHome() + '\data', True, True, True);
    DelTree(DataHome() + '\backups', True, True, True);
    RemoveDir(DataHome());
    DelTree(ExpandConstant('{app}\data'), True, True, True);
    DelTree(ExpandConstant('{app}\backups'), True, True, True);
  end;
  { The folder goes only when nothing is left in it. }
  RemoveDir(ExpandConstant('{app}'));
end;
