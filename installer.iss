#ifndef PackageStage
  #error "Use package.ps1 to prepare the installer payload."
#endif

[Setup]
AppId={{AA6623C3-22F9-4AB8-A57E-60835F1F7DCE}
AppName=Linde
AppVersion=1.4.0
AppPublisher=NachoPola16
DefaultDirName={localappdata}\Programs\Linde
; The first releases installed into a folder with the previous name.
UsePreviousAppDir=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.26100
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\linde\linde.exe
SetupIconFile=linde\linde.ico
OutputBaseFilename=Linde-Setup-x64
Compression=lzma2
WizardStyle=modern
SetupMutex=LindeSetup

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
spanish.StartupTask=Iniciar Linde al entrar en Windows
english.StartupTask=Start Linde when signing in
spanish.LaunchApp=Abrir Linde
english.LaunchApp=Open Linde

[Tasks]
Name: "startup"; Description: "{cm:StartupTask}"

[InstallDelete]
Type: filesandordirs; Name: "{localappdata}\Programs\Fijar Ventanas"
Type: filesandordirs; Name: "{app}\fijar-ventanas"
Type: filesandordirs; Name: "{app}\pin-ventana"
Type: files; Name: "{userstartup}\Fijar ventanas ancladas.lnk"

[Registry]
; Linde writes this value itself (Settings > Start Linde when signing in). Without this line it would stay
; behind after uninstalling, pointing at an executable that no longer exists.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "Linde"; ValueType: none; Flags: uninsdeletevalue dontcreatekey

[Files]
Source: "{#PackageStage}\linde\linde.exe"; DestDir: "{app}\linde"; Flags: ignoreversion
Source: "{#PackageStage}\linde-pin\linde-pin.exe"; DestDir: "{app}\linde-pin"; Flags: ignoreversion
Source: "{#PackageStage}\docs\images\panel.png"; DestDir: "{app}\docs\images"; Flags: ignoreversion
Source: "{#PackageStage}\docs\ROADMAP.md"; DestDir: "{app}\docs"; Flags: ignoreversion
Source: "{#PackageStage}\README.md"; DestDir: "{app}"; Flags: ignoreversion

Source: "{#PackageStage}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{userprograms}\Linde"; Filename: "{app}\linde\linde.exe"; WorkingDir: "{app}"
Name: "{userstartup}\Linde"; Filename: "{app}\linde\linde.exe"; Parameters: "--bandeja"; WorkingDir: "{app}"; Tasks: startup

[Code]
var
  // Remembered before the resident is closed below, so an in-app (silent) update can start it again.
  WasRunningAntes: Boolean;

// Check: must name a function, the remembered flag lives in WasRunningAntes.
function WasRunning: Boolean;
begin
  Result := WasRunningAntes;
end;

// Close any running resident, under either name, before replacing the files.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Rutas: array[0..2] of String;
  I, Codigo: Integer;
begin
  WasRunningAntes := FindWindowByWindowName('LindeOculta') <> 0;
  Rutas[0] := ExpandConstant('{localappdata}\Programs\Fijar Ventanas\fijar-ventanas\fijar-ventanas.exe');
  Rutas[1] := ExpandConstant('{app}\linde\linde.exe');
  Rutas[2] := ExpandConstant('{app}\fijar-ventanas\fijar-ventanas.exe');
  for I := 0 to 2 do
    if FileExists(Rutas[I]) then
    begin
      Exec(Rutas[I], '--salir', '', SW_HIDE, ewWaitUntilTerminated, Codigo);
      Sleep(1500);
    end;
  Result := '';
end;

[Run]
Filename: "{app}\linde\linde.exe"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent
; An in-app update runs this installer silently: bring back the resident that was running before.
Filename: "{app}\linde\linde.exe"; Parameters: "--bandeja"; Flags: nowait skipifnotsilent; Check: WasRunning
