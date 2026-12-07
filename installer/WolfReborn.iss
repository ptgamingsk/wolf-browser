#define AppName "WOLF Browser"
#ifndef AppVersion
  #define AppVersion "0.3.0"
#endif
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
DisableWelcomePage=no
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
SetupMutex=PTGamingSK.WOLF.Setup
CloseApplications=no
RestartApplications=no
ShowLanguageDialog=yes
VersionInfoVersion={#AppVersion}.0
VersionInfoCompany=PTGamingSK

[Languages]
Name: "slovak"; MessagesFile: "compiler:Languages\Slovak.isl"
Name: "czech"; MessagesFile: "compiler:Languages\Czech.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
slovak.TestWarning=Vývojová testovacia verzia. Nepoužívajte skutočné heslá ani citlivé účty.
czech.TestWarning=Vývojová testovací verze. Nepoužívejte skutečná hesla ani citlivé účty.
english.TestWarning=Experimental development build. Do not use real passwords or sensitive accounts.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "C:\wolf-gecko\obj-wolf\dist\firefox\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

Source: "..\branding\wolf.ico"; DestDir: "{app}"; Flags: ignoreversion
#ifdef IncludeUpdateController
Source: "C:\wolf-controller\*"; DestDir: "{localappdata}\PTGamingSK\WOLF Reborn Lab\UpdateController"; Flags: ignoreversion recursesubdirs createallsubdirs
#endif

[InstallDelete]
Type: files; Name: "{autoprograms}\WOLF Reborn Lab.lnk"
Type: files; Name: "{autoprograms}\WOLF Reborn Lab - PTGamingSK.lnk"
Type: files; Name: "{autodesktop}\WOLF Reborn Lab.lnk"
Type: files; Name: "{autoprograms}\WOLF Browser - Gecko Test.lnk"
Type: files; Name: "{autoprograms}\WOLF Browser - Gecko Test - PTGamingSK.lnk"
Type: files; Name: "{autodesktop}\WOLF Browser - Gecko Test.lnk"
Type: files; Name: "{autoprograms}\WOLF Browser - PTGamingSK.lnk"

[Dirs]
Name: "{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile"; Flags: uninsneveruninstall
Name: "{localappdata}\PTGamingSK\WOLF Reborn Lab\Profile-PTGamingSK"; Flags: uninsneveruninstall

[Icons]
Name: "{autoprograms}\WOLF Browser"; Filename: "{app}\wolf-google\wolf-google.exe"; Parameters: "launch"; IconFilename: "{app}\wolf.ico"
Name: "{autodesktop}\WOLF Browser"; Filename: "{app}\wolf-google\wolf-google.exe"; Parameters: "launch"; IconFilename: "{app}\wolf.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\wolf-google\wolf-google.exe"; Parameters: "launch"; Description: "{cm:LaunchProgram,WOLF Browser}"; Flags: nowait postinstall skipifsilent unchecked

[Code]
procedure InitializeWizard();
begin
  { Keep the experimental notice visible in the ordinary wizard, not in a separate dialog. }
  WizardForm.WelcomeLabel2.Caption := WizardForm.WelcomeLabel2.Caption + #13#10 + #13#10 + CustomMessage('TestWarning');
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Root, Ini, Lang, Marker, PrefDir: String;
  Stored: AnsiString;
  I: Integer;
  FindRec: TFindRec;
begin
  if CurStep <> ssPostInstall then Exit;
  if not SaveStringToFile(ExpandConstant('{app}\wolf-update-version.txt'), '{#AppVersion}', False) then
    RaiseException('Could not write WOLF installation version');
  Root := ExpandConstant('{localappdata}\PTGamingSK\WOLF Reborn Lab\');
  { Store the first installer choice separately from individual Gecko profile prefs.
    Updates retain it and never edit prefs.js or user.js. }
  Marker := Root + 'wolf-install-language.txt';
  Lang := '';
  if LoadStringFromFile(Marker, Stored) then begin
    if (Stored = 'sk') or (Stored = 'cs') or (Stored = 'en-US') then Lang := Stored;
  end;
  if Lang = '' then begin
    if ActiveLanguage = 'slovak' then Lang := 'sk'
    else if ActiveLanguage = 'czech' then Lang := 'cs'
    else Lang := 'en-US';
    if not SaveStringToFile(Marker, Lang, False) then
      RaiseException('Could not save WOLF installation language');
  end;
  PrefDir := ExpandConstant('{app}\defaults\pref');
  if not ForceDirectories(PrefDir) then
    RaiseException('Could not create language preferences directory');
  if not SaveStringToFile(PrefDir + '\zzz-wolf-language.js',
    'pref("intl.locale.requested", "' + Lang + '");' + #13#10, False) then
    RaiseException('Could not set WOLF default language');
  for I := 0 to 1 do begin
    if I = 0 then Ini := Root + 'Profile\compatibility.ini'
    else Ini := Root + 'Profile-PTGamingSK\compatibility.ini';
    if FileExists(Ini) then begin
      if not SetIniString('Compatibility', 'InvalidateCaches', '1', Ini) then
        Log('Could not mark profile startup caches for refresh: ' + Ini);
    end;
  end;
  { Existing custom profiles must also refresh startup chrome after updates. }
  if FindFirst(Root + 'Profile-WOLF-*', FindRec) then begin
    try
      repeat
        if ((FindRec.Attributes and $10) <> 0) and ((FindRec.Attributes and $400) = 0) then begin
          Ini := Root + FindRec.Name + '\compatibility.ini';
          if FileExists(Ini) then begin
            if not SetIniString('Compatibility', 'InvalidateCaches', '1', Ini) then
              Log('Could not mark custom profile startup caches for refresh: ' + Ini);
          end;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;
