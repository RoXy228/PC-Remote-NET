#define MyAppName "PC Remote"
#define MyAppId "{{C54B8E67-ACF2-4C5A-B7C7-2F9C9C45E000}"
#define MyAppExeName "PCRemote.exe"
#define MyServiceExeName "PCRemote.Service.exe"
#define MyUninstallHostExeName "PCRemote.UninstallHost.exe"
#define MyServiceName "PCRemoteService"
#define MyAppVersion "1.3"
#define MyUninstallRegKey "Software\Microsoft\Windows\CurrentVersion\Uninstall\{C54B8E67-ACF2-4C5A-B7C7-2F9C9C45E000}_is1"
[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
VersionInfoVersion={#MyAppVersion}.0.0

DefaultDirName={commonpf}\PC Remote
DefaultGroupName=PC Remote

OutputDir=output
OutputBaseFilename=PCRemoteInnerSetup

Compression=lzma
SolidCompression=yes

ArchitecturesInstallIn64BitMode=x64os
PrivilegesRequired=admin

SetupIconFile=icon.ico
SetupLogging=yes
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"


; =====================================================
; FILES
; =====================================================

[Files]

Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs


; =====================================================
; SHORTCUTS
; =====================================================

[Icons]

Name: "{group}\PC Remote"; Filename: "{app}\{#MyAppExeName}"
Name: "{commondesktop}\PC Remote"; Filename: "{app}\{#MyAppExeName}"

[Registry]
Root: HKCR; Subkey: "pcremote"; ValueType: string; ValueData: "URL:PC Remote protocol"; Flags: uninsdeletekey
Root: HKCR; Subkey: "pcremote"; ValueName: "URL Protocol"; ValueType: string; ValueData: ""; Flags: uninsdeletekey
Root: HKCR; Subkey: "pcremote\DefaultIcon"; ValueType: string; ValueData: "{app}\{#MyAppExeName},0"; Flags: uninsdeletekey
Root: HKCR; Subkey: "pcremote\shell\open\command"; ValueType: string; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Flags: uninsdeletekey


; =====================================================
; RUN
; =====================================================

[Run]

Filename: "{app}\{#MyAppExeName}"; Flags: nowait postinstall runascurrentuser skipifsilent


; =====================================================
; FIREWALL RULE
; =====================================================

Filename: "netsh"; \
Parameters: "advfirewall firewall add rule name=""PCRemote"" dir=in action=allow protocol=TCP localport=5055"; \
Flags: runhidden


; =====================================================
; UNINSTALL
; =====================================================

[UninstallRun]

Filename: "taskkill.exe"; Parameters: "/IM {#MyAppExeName} /F"; Flags: runhidden; RunOnceId: "StopPCRemoteApp"

Filename: "sc.exe"; Parameters: "stop {#MyServiceName}"; Flags: runhidden; RunOnceId: "StopPCRemoteService"
Filename: "sc.exe"; Parameters: "delete {#MyServiceName}"; Flags: runhidden; RunOnceId: "DeletePCRemoteService"

Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""PCRemote"""; Flags: runhidden; RunOnceId: "DeletePCRemoteFirewallRule"

[InstallDelete]

Type: files; Name: "{app}\PCRemote.Service.exe"

; =====================================================
; SERVICE MANAGEMENT
; =====================================================

[Code]

function ServiceExists(ServiceName: string): Boolean;
var
  ResultCode: Integer;
begin
  Exec('sc.exe','query "' + ServiceName + '"','',SW_HIDE,ewWaitUntilTerminated,ResultCode);
  Result := (ResultCode = 0);
end;


procedure StopAndDeleteService(ServiceName: string);
var
  ResultCode: Integer;
begin
  Exec('sc.exe','stop "' + ServiceName + '"','',SW_HIDE,ewWaitUntilTerminated,ResultCode);
  Sleep(1000);
  Exec('sc.exe','delete "' + ServiceName + '"','',SW_HIDE,ewWaitUntilTerminated,ResultCode);
end;


procedure CreateAndStartService();
var
  ResultCode: Integer;
  SvcPath: string;
begin
  SvcPath := ExpandConstant('{app}\{#MyServiceExeName}');

  if ServiceExists('{#MyServiceName}') then
    StopAndDeleteService('{#MyServiceName}');

  Exec(
    'sc.exe',
    'create {#MyServiceName} binPath= "' + SvcPath + '" start= auto',
    '',
    SW_HIDE,
    ewWaitUntilTerminated,
    ResultCode
  );

  Exec(
    'sc.exe',
    'start {#MyServiceName}',
    '',
    SW_HIDE,
    ewWaitUntilTerminated,
    ResultCode
  );

  Exec(
    'sc.exe',
    'failure {#MyServiceName} reset= 0 actions= restart/5000/restart/5000/restart/5000',
    '',
    SW_HIDE,
    ewWaitUntilTerminated,
    ResultCode
  );
end;


procedure ConfigureCustomUninstallShell();
var
  UninstallString: string;
  QuietUninstallString: string;
begin
  UninstallString := '"' + ExpandConstant('{app}\{#MyUninstallHostExeName}') + '"';
  QuietUninstallString := '"' + ExpandConstant('{uninstallexe}') + '" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART';

  RegWriteStringValue(HKLM64, '{#MyUninstallRegKey}', 'UninstallString', UninstallString);
  RegWriteStringValue(HKLM64, '{#MyUninstallRegKey}', 'QuietUninstallString', QuietUninstallString);
end;


function InitializeSetup(): Boolean;
begin
  if ServiceExists('{#MyServiceName}') then
    StopAndDeleteService('{#MyServiceName}');

  Result := True;
end;


procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    CreateAndStartService();
    ConfigureCustomUninstallShell();
  end;
end;


procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'PCRemote');
end;
