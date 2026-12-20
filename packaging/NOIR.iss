[Setup]
AppId={{439D0480-2B08-46A1-B987-E9D1357FA351}
AppName=NOIR
AppVersion=0.5.0
VersionInfoVersion=0.5.0.0
AppPublisher=NOIR
AppPublisherURL=https://github.com/Shahzar07/NOIR
AppSupportURL=https://github.com/Shahzar07/NOIR/issues
DefaultDirName={localappdata}\Programs\NOIR
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\NOIR.exe
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=yes
WizardStyle=modern
SetupIconFile=..\Desktop\noir.ico
OutputDir=..\dist
OutputBaseFilename=NOIR-0.5.0-Setup-x64
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=no
AppMutex=Local\NoirVoiceNotepad01
MinVersion=10.0
[Messages]
WelcomeLabel1=Welcome to NOIR
WelcomeLabel2=Speak in English, review the next action, and stay in control.%n%nSetup installs NOIR and three local speech models for this Windows account. Use the Microsoft Edge WebView2 Runtime for voice capture. Cloud features are optional.%n%nThis preview is unsigned. Review the source and checksum before installing.
[Tasks]
Name: "desktopicon"; Description: "Add a desktop shortcut"; Flags: unchecked
[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion
[Icons]
Name: "{userprograms}\NOIR"; Filename: "{app}\NOIR.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\NOIR"; Filename: "{app}\NOIR.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\NOIR.exe"; Description: "Launch NOIR"; Flags: postinstall nowait skipifsilent
