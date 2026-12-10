#ifndef PackageStage
  #error "Use package.ps1 to prepare the installer payload."
#endif

[Setup]
AppId={{AA6623C3-22F9-4AB8-A57E-60835F1F7DCE}
AppName=Fijar Ventanas
AppVersion=1.0.0
AppPublisher=NachoPola16
DefaultDirName={localappdata}\Programs\Fijar Ventanas
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.26100
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\fijar-ventanas\fijar-ventanas.exe
OutputBaseFilename=FijarVentanas-Setup-x64
Compression=lzma2
WizardStyle=modern
SetupMutex=FijarVentanasSetup

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
spanish.StartupTask=Iniciar Fijar Ventanas al entrar en Windows
english.StartupTask=Start Fijar Ventanas when signing in
spanish.LaunchApp=Abrir Fijar Ventanas
english.LaunchApp=Open Fijar Ventanas

[Tasks]
Name: "startup"; Description: "{cm:StartupTask}"

[Files]
Source: "{#PackageStage}\fijar-ventanas\fijar-ventanas.exe"; DestDir: "{app}\fijar-ventanas"; Flags: ignoreversion
Source: "{#PackageStage}\pin-ventana\pin-ventana.exe"; DestDir: "{app}\pin-ventana"; Flags: ignoreversion
Source: "{#PackageStage}\docs\images\panel.png"; DestDir: "{app}\docs\images"; Flags: ignoreversion
Source: "{#PackageStage}\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PackageStage}\docs\*"; DestDir: "{app}\docs"; Flags: ignoreversion recursesubdirs skipifsourcedoesntexist
Source: "{#PackageStage}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{userprograms}\Fijar Ventanas"; Filename: "{app}\fijar-ventanas\fijar-ventanas.exe"; WorkingDir: "{app}"
Name: "{userstartup}\Fijar ventanas ancladas"; Filename: "{app}\fijar-ventanas\fijar-ventanas.exe"; Parameters: "--bandeja"; WorkingDir: "{app}"; Tasks: startup

[Run]
Filename: "{app}\fijar-ventanas\fijar-ventanas.exe"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent
