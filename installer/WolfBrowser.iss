#define AppName "WOLF Browser"
#define AppVersion "1.11.11"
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
OutputBaseFilename=WOLF-Browser-Setup-1.11.11-x64
SetupIconFile=..\wolf.ico
UninstallDisplayIcon={app}\{#AppExe}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
VersionInfoVersion=1.11.11.0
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

Filename: "{app}\{#AppExe}"; Parameters: "{code:WolfRestartArgs}"; Flags: nowait skipifnotsilent; Check: ShouldWolfRestart

[Code]
function OpenProcess(Access: LongWord; Inherit: Boolean; Pid: LongWord): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function WaitForSingleObject(Handle: THandle; Milliseconds: LongWord): LongWord;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function IsWolfUpdate(): Boolean;
begin
  Result := ExpandConstant('{param:WOLFUPDATE|0}') = '1';
end;

function ShouldWolfRestart(): Boolean;
begin
  Result := IsWolfUpdate() and (ExpandConstant('{param:WOLFRESTART|1}') = '1');
end;

function WolfRestartArgs(Param: String): String;
var
  Profile: String;
  I: Integer;
begin
  Result := '';
  Profile := ExpandConstant('{param:WOLFPROFILE|}');
  if Length(Profile) <> 32 then Exit;
  for I := 1 to Length(Profile) do
    if Pos(Profile[I], '0123456789abcdefABCDEF') = 0 then Exit;
  Result := '--profile ' + Profile;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Pid: Integer;
  Handle: THandle;
  Status: LongWord;
begin
  Result := '';
  if not IsWolfUpdate() then Exit;
  Pid := StrToIntDef(ExpandConstant('{param:WOLFWAITPID|0}'), 0);
  if Pid <= 0 then begin Result := 'Missing browser process ID.'; Exit; end;
  Handle := OpenProcess($00100000, False, Pid);
  if Handle = 0 then Exit;
  try
    Status := WaitForSingleObject(Handle, 30000);
    if Status <> 0 then Result := 'Close WOLF Browser before updating and run Setup again.';
  finally
    CloseHandle(Handle);
  end;
end;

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
