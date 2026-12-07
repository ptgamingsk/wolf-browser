#define AppName "WOLF Browser"
#define AppVersion "0.1.6"
[Setup]
AppId=PTGamingSK.WOLF.Reborn.Lab
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=PTGamingSK
AppPublisherURL=https://ptgamingsk.github.io/
AppSupportURL=https://github.com/ptgamingsk/wolf-browser/issues
DefaultDirName={localappdata}\Programs\PTGamingSK\WOLF Reborn Lab
DefaultGroupName=WOLF Browser
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
OutputDir=..\installer-output
OutputBaseFilename=WOLF-Browser-Setup-x64
SetupIconFile=..\branding\wolf.ico
UninstallDisplayIcon={app}\wolf.ico
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=no
RestartApplications=no
ShowLanguageDialog=yes
VersionInfoVersion=0.1.6.0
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

Source: "..\branding\wolf.ico"; DestDir: "{app}"; Flags: ignoreversion

[InstallDelete]
Type: files; Name: "{autoprograms}\WOLF Reborn Lab.lnk"
Type: files; Name: "{autoprograms}\WOLF Reborn Lab - PTGamingSK.lnk"
Type: files; Name: "{autodesktop}\WOLF Reborn Lab.lnk"
Type: files; Name: "{autoprograms}\WOLF Browser - Gecko Test.lnk"
Type: files; Name: "{autoprograms}\WOLF Browser - Gecko Test - PTGamingSK.lnk"
Type: files; Name: "{autodesktop}\WOLF Browser - Gecko Test.lnk"

[Dirs]
Name: "{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile"; Flags: uninsneveruninstall
Name: "{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile-PTGamingSK"; Flags: uninsneveruninstall

[Icons]
Name: "{autoprograms}\WOLF Browser"; Filename: "{app}\firefox.exe"; Parameters: "-profile ""{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile"""; IconFilename: "{app}\wolf.ico"
Name: "{autoprograms}\WOLF Browser - PTGamingSK"; Filename: "{app}\firefox.exe"; Parameters: "-profile ""{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile-PTGamingSK"""; IconFilename: "{app}\wolf.ico"
Name: "{autodesktop}\WOLF Browser"; Filename: "{app}\firefox.exe"; Parameters: "-profile ""{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile"""; IconFilename: "{app}\wolf.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\firefox.exe"; Parameters: "-profile ""{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile"""; Description: "{cm:LaunchProgram,WOLF Browser}"; Flags: nowait postinstall skipifsilent unchecked

[Code]
function InitializeSetup(): Boolean;
begin
  Result := True;
  if not WizardSilent then
    Result := MsgBox(CustomMessage('TestWarning'), mbConfirmation, MB_OKCANCEL) = IDOK;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Root, Ini: String;
  I: Integer;
begin
  if CurStep <> ssPostInstall then Exit;
  Root := ExpandConstant('{localappdata}\PTGamingSK\WOLF Reborn Lab\');
  for I := 0 to 1 do begin
    if I = 0 then Ini := Root + 'Profile\compatibility.ini'
    else Ini := Root + 'Profile-PTGamingSK\compatibility.ini';
    if FileExists(Ini) then begin
      if not SetIniString('Compatibility', 'InvalidateCaches', '1', Ini) then
        Log('Could not mark profile startup caches for refresh: ' + Ini);
    end;
  end;
end;
