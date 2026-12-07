#define AppName "WOLF Browser REBORN (Experimental)"
#define AppVersion "0.1.1"
[Setup]
AppId=PTGamingSK.WOLF.Reborn.Lab
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=PTGamingSK
AppPublisherURL=https://ptgamingsk.github.io/
AppSupportURL=https://github.com/ptgamingsk/wolf-browser/issues
DefaultDirName={localappdata}\Programs\PTGamingSK\WOLF Reborn Lab
DefaultGroupName=WOLF Reborn Lab
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
OutputDir=..\installer-output
OutputBaseFilename=WOLF-Browser-REBORN-Setup-x64
SetupIconFile=..\branding\wolf.ico
UninstallDisplayIcon={app}\firefox.exe
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=no
RestartApplications=no
ShowLanguageDialog=yes
VersionInfoVersion=0.1.1.0
VersionInfoCompany=PTGamingSK

[Languages]
Name: "slovak"; MessagesFile: "compiler:Languages\Slovak.isl"
Name: "czech"; MessagesFile: "compiler:Languages\Czech.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
slovak.TestWarning=Vývojová testovacia verzia. Nepoužívajte skutočné heslá ani citlivé účty. Jazyk prehliadača zatiaľ nie je zaručený.
czech.TestWarning=Vývojová testovací verze. Nepoužívejte skutečná hesla ani citlivé účty. Jazyk prohlížeče zatím není zaručen.
english.TestWarning=Experimental development build. Do not use real passwords or sensitive accounts. Browser language is not yet guaranteed.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "C:\wolf-gecko\obj-wolf\dist\firefox\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Dirs]
Name: "{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile"; Flags: uninsneveruninstall
Name: "{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile-PTGamingSK"; Flags: uninsneveruninstall

[Icons]
Name: "{autoprograms}\WOLF Reborn Lab"; Filename: "{app}\firefox.exe"; Parameters: "-profile ""{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile"""; IconFilename: "{app}\firefox.exe"
Name: "{autoprograms}\WOLF Reborn Lab - PTGamingSK"; Filename: "{app}\firefox.exe"; Parameters: "-profile ""{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile-PTGamingSK"""; IconFilename: "{app}\firefox.exe"
Name: "{autodesktop}\WOLF Reborn Lab"; Filename: "{app}\firefox.exe"; Parameters: "-profile ""{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile"""; IconFilename: "{app}\firefox.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\firefox.exe"; Parameters: "-profile ""{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile"""; Description: "{cm:LaunchProgram,WOLF Reborn Lab}"; Flags: nowait postinstall skipifsilent unchecked

[Code]
function InitializeSetup(): Boolean;
begin
  Result := True;
  if not WizardSilent then
    Result := MsgBox(CustomMessage('TestWarning'), mbConfirmation, MB_OKCANCEL) = IDOK;
end;
