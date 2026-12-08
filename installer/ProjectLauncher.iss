; Instalador de Project Launcher (F12-08). Por usuario y sin administrador: el programa y sus datos (carpeta data,
; junto al ejecutable) quedan en %LOCALAPPDATA%\Programs\Project Launcher. Actualizar conserva los datos; desinstalar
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
AppName=Project Launcher
AppVersion={#AppVersion}
AppVerName=Project Launcher {#AppVersion}
AppPublisher=Project Launcher
DefaultDirName={autopf}\Project Launcher
DefaultGroupName=Project Launcher
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
OutputDir={#OutputFolder}
OutputBaseFilename=ProjectLauncher-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
UninstallDisplayIcon={app}\ProjectLauncher.exe
UninstallDisplayName=Project Launcher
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
spanish.ConsoleName=Project Launcher (modo consola)
english.ConsoleName=Project Launcher (console mode)
spanish.Notices=Avisos de terceros
english.Notices=Third-party notices
spanish.DeleteDataQuestion=¿Quieres borrar también tus datos de Project Launcher (perfiles, biblioteca, música, recursos y respaldos)?%n%nSi eliges No, se conservan en %1 y la próxima instalación los usará.
english.DeleteDataQuestion=Do you also want to delete your Project Launcher data (profiles, library, music, resources and backups)?%n%nIf you choose No, it is kept in %1 and the next installation will use it.

[Tasks]
Name: "desktop"; Description: "{cm:DesktopShortcut}"; Flags: unchecked
Name: "console"; Description: "{cm:ConsoleShortcut}"; Flags: unchecked

[Files]
Source: "{#Portable}\*"; DestDir: "{app}"; Excludes: "*.log,\data\*,\backups\*"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Project Launcher"; Filename: "{app}\ProjectLauncher.exe"; WorkingDir: "{app}"
Name: "{autoprograms}\{cm:ConsoleName}"; Filename: "{app}\ProjectLauncher.exe"; Parameters: "-- --console"; WorkingDir: "{app}"; Tasks: console
Name: "{autodesktop}\Project Launcher"; Filename: "{app}\ProjectLauncher.exe"; WorkingDir: "{app}"; Tasks: desktop

[Run]
Filename: "{app}\ProjectLauncher.exe"; Description: "{cm:LaunchProgram,Project Launcher}"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DeleteData: Boolean;
begin
  if CurUninstallStep <> usPostUninstall then
    exit;
  DeleteData := Pos('/DELETEDATA', Uppercase(GetCmdTail)) > 0;
  if not DeleteData and not UninstallSilent and DirExists(ExpandConstant('{app}\data')) then
    DeleteData := SuppressibleMsgBox(FmtMessage(CustomMessage('DeleteDataQuestion'), [ExpandConstant('{app}')]),
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES;
  if DeleteData then
  begin
    DelTree(ExpandConstant('{app}\data'), True, True, True);
    DelTree(ExpandConstant('{app}\backups'), True, True, True);
  end;
  { The folder goes only when nothing is left in it. }
  RemoveDir(ExpandConstant('{app}'));
end;
