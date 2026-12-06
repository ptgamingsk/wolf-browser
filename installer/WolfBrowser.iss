#define AppName "WOLF Browser"
#define AppVersion "1.7.0"
#define AppExe "WOLF Browser.exe"

[Setup]
AppId=PTGamingSK.WOLF.Browser
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=PTGamingSK
AppPublisherURL=https://ptgamingsk.github.io/
AppSupportURL=https://github.com/ptgamingsk/wolf-browser/issues
DefaultDirName={localappdata}\Programs\PTGamingSK\WOLF Browser
DefaultGroupName=WOLF Browser
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
OutputDir=..\installer-output
OutputBaseFilename=WOLF-Browser-Setup-1.7.0-x64
SetupIconFile=..\wolf.ico
UninstallDisplayIcon={app}\{#AppExe}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
VersionInfoVersion=1.7.0.0
VersionInfoCompany=PTGamingSK

[Languages]
Name: "czech"; MessagesFile: "compiler:Languages\Czech.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\WOLF Browser"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\WOLF Browser"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,WOLF Browser}"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup(): Boolean;
var
  Version: String;
  Key: String;
begin
  Key := 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  Result := True;
  if not ((RegQueryStringValue(HKLM32, Key, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0')) or
          (RegQueryStringValue(HKCU32, Key, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0'))) then
  begin
    if MsgBox('Microsoft Edge WebView2 Runtime could not be detected. WOLF Browser requires it. Continue installation? You may need to install the runtime separately from microsoft.com.', mbConfirmation, MB_YESNO) = IDNO then
      Result := False;
  end;
end;
