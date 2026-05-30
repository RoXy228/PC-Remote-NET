#define MyAppName "PC Remote"
#define MyAppId "{{C54B8E67-ACF2-4C5A-B7C7-2F9C9C45E000}"
#define MyAppExeName "PCRemote.exe"
#define MyServiceExeName "PCRemote.Service.exe"
#define MyUninstallHostExeName "PCRemote.UninstallHost.exe"
#define MyServiceName "PCRemoteService"
#define MyAppVersion "1.0.1"
#define MyUninstallRegKey "Software\Microsoft\Windows\CurrentVersion\Uninstall\{C54B8E67-ACF2-4C5A-B7C7-2F9C9C45E000}_is1"
#define WizardSidebarBmp "wizard-sidebar.bmp"
#define WizardSmallBmp "wizard-small.bmp"
#define BrandMainColor "#1B2838"
#define BrandPanelColor "#16202D"
#define BrandSurfaceColor "#1F2E3F"
#define BrandAccentColor "#1B75D0"
#define BrandTextColor "#C7D5E0"
#define BrandMutedColor "#8F98A0"

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}

DefaultDirName={commonpf}\PC Remote
DefaultGroupName=PC Remote

OutputDir=output
OutputBaseFilename=PCRemoteInnerSetup

Compression=lzma
SolidCompression=yes
WizardStyle=modern dark includetitlebar
WizardSizePercent=110
WizardImageFile={#WizardSidebarBmp}
WizardSmallImageFile={#WizardSmallBmp}
WizardImageStretch=no

ArchitecturesInstallIn64BitMode=x64os
PrivilegesRequired=admin

SetupIconFile=icon.ico
SetupLogging=yes
UninstallDisplayIcon={app}\{#MyAppExeName}


[Languages]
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


; =====================================================
; RUN
; =====================================================

[Run]

Filename: "{app}\{#MyAppExeName}"; Flags: nowait postinstall runascurrentuser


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

var
  VpnWarnPage: TWizardPage;
  VpnWarnCard: TPanel;
  VpnWarnAccent: TPanel;
  VpnWarnText: TNewStaticText;
  VpnCheckBox: TNewCheckBox;


function BrandColor(const HexColor: string): TColor;
begin
  Result := StrToColor(HexColor);
end;


procedure StylePanelCard(Panel: TPanel; const HexColor: string);
begin
  Panel.BevelKind := bkFlat;
  Panel.BevelOuter := bvNone;
  Panel.ParentBackground := False;
  Panel.Color := BrandColor(HexColor);
end;


procedure StyleStaticText(Control: TNewStaticText; const HexColor: string; FontSize: Integer; Bold: Boolean);
begin
  Control.Font.Color := BrandColor(HexColor);
  if FontSize > 0 then
    Control.Font.Size := FontSize;

  if Bold then
    Control.Font.Style := [fsBold]
  else
    Control.Font.Style := [];
end;


procedure ApplyBrandToControlTree(Parent: TWinControl);
var
  I: Integer;
  Control: TControl;
begin
  for I := 0 to Parent.ControlCount - 1 do
  begin
    Control := Parent.Controls[I];

    if Control is TPanel then
      StylePanelCard(TPanel(Control), '{#BrandPanelColor}')
    else if Control is TNewStaticText then
      TNewStaticText(Control).Font.Color := BrandColor('{#BrandTextColor}')
    else if Control is TLabel then
      TLabel(Control).Font.Color := BrandColor('{#BrandTextColor}')
    else if Control is TNewCheckBox then
      TNewCheckBox(Control).Font.Color := BrandColor('{#BrandTextColor}')
    else if Control is TEdit then
    begin
      TEdit(Control).Color := BrandColor('{#BrandSurfaceColor}');
      TEdit(Control).Font.Color := BrandColor('{#BrandTextColor}');
    end
    else if Control is TPasswordEdit then
    begin
      TPasswordEdit(Control).Color := BrandColor('{#BrandSurfaceColor}');
      TPasswordEdit(Control).Font.Color := BrandColor('{#BrandTextColor}');
    end
    else if Control is TNewMemo then
    begin
      TNewMemo(Control).Color := BrandColor('{#BrandSurfaceColor}');
      TNewMemo(Control).Font.Color := BrandColor('{#BrandTextColor}');
    end
    else if Control is TRichEditViewer then
    begin
      TRichEditViewer(Control).Color := BrandColor('{#BrandSurfaceColor}');
      TRichEditViewer(Control).Font.Color := BrandColor('{#BrandTextColor}');
      TRichEditViewer(Control).ParentColor := False;
    end
    else if Control is TNewComboBox then
    begin
      TNewComboBox(Control).Color := BrandColor('{#BrandSurfaceColor}');
      TNewComboBox(Control).Font.Color := BrandColor('{#BrandTextColor}');
    end
    else if Control is TNewCheckListBox then
    begin
      TNewCheckListBox(Control).Color := BrandColor('{#BrandSurfaceColor}');
      TNewCheckListBox(Control).Font.Color := BrandColor('{#BrandTextColor}');
      TNewCheckListBox(Control).BorderStyle := bsSingle;
    end
    else if Control is TNewListBox then
    begin
      TNewListBox(Control).Color := BrandColor('{#BrandSurfaceColor}');
      TNewListBox(Control).Font.Color := BrandColor('{#BrandTextColor}');
    end;

    if Control is TWinControl then
      ApplyBrandToControlTree(TWinControl(Control));
  end;
end;


procedure ApplyWizardBranding;
begin
  WizardForm.Color := BrandColor('{#BrandMainColor}');
  ApplyBrandToControlTree(WizardForm);

  StyleStaticText(WizardForm.WelcomeLabel1, '{#BrandTextColor}', 18, True);
  StyleStaticText(WizardForm.WelcomeLabel2, '{#BrandMutedColor}', 10, False);
  StyleStaticText(WizardForm.PageNameLabel, '{#BrandTextColor}', 16, True);
  StyleStaticText(WizardForm.PageDescriptionLabel, '{#BrandMutedColor}', 10, False);
  StyleStaticText(WizardForm.FinishedHeadingLabel, '{#BrandTextColor}', 18, True);
  StyleStaticText(WizardForm.FinishedLabel, '{#BrandMutedColor}', 10, False);

  WizardForm.DirEdit.Color := BrandColor('{#BrandSurfaceColor}');
  WizardForm.DirEdit.Font.Color := BrandColor('{#BrandTextColor}');
  WizardForm.ReadyMemo.Color := BrandColor('{#BrandSurfaceColor}');
  WizardForm.ReadyMemo.Font.Color := BrandColor('{#BrandTextColor}');
end;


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

procedure VpnCheckChanged(Sender: TObject);
begin
  WizardForm.NextButton.Enabled := VpnCheckBox.Checked;
end;


procedure CurPageChanged(CurPageID: Integer);
begin

  if Assigned(VpnWarnPage) and (CurPageID = VpnWarnPage.ID) then
    WizardForm.NextButton.Enabled := VpnCheckBox.Checked
  else
    WizardForm.NextButton.Enabled := True;

end;


procedure CreateVpnWarningPage;
begin
  VpnWarnPage :=
    CreateCustomPage(
      wpWelcome,
      'Важно перед использованием',
      'VPN / Proxy могут мешать работе сервера'
    );

  VpnWarnPage.Surface.Color := BrandColor('{#BrandPanelColor}');
  VpnWarnPage.Surface.ParentBackground := False;

  VpnWarnCard := TPanel.Create(VpnWarnPage);
  VpnWarnCard.Parent := VpnWarnPage.Surface;
  VpnWarnCard.Left := 0;
  VpnWarnCard.Top := ScaleY(8);
  VpnWarnCard.Width := VpnWarnPage.SurfaceWidth;
  VpnWarnCard.Height := ScaleY(142);
  StylePanelCard(VpnWarnCard, '{#BrandSurfaceColor}');

  VpnWarnAccent := TPanel.Create(VpnWarnPage);
  VpnWarnAccent.Parent := VpnWarnCard;
  VpnWarnAccent.Left := ScaleX(18);
  VpnWarnAccent.Top := ScaleY(18);
  VpnWarnAccent.Width := ScaleX(4);
  VpnWarnAccent.Height := ScaleY(92);
  StylePanelCard(VpnWarnAccent, '{#BrandAccentColor}');

  VpnWarnText := TNewStaticText.Create(VpnWarnPage);
  VpnWarnText.Parent := VpnWarnCard;
  VpnWarnText.Left := ScaleX(36);
  VpnWarnText.Top := ScaleY(18);
  VpnWarnText.Width := VpnWarnCard.Width - ScaleX(54);
  VpnWarnText.Height := ScaleY(98);
  VpnWarnText.AutoSize := False;
  VpnWarnText.WordWrap := True;
  VpnWarnText.Caption :=
    'Использование VPN или Proxy может мешать подключению.' + #13#10 +
    'Это касается и мобильного клиента.' + #13#10#13#10 +
    'Перед использованием рекомендуется отключить VPN.';
  StyleStaticText(VpnWarnText, '{#BrandTextColor}', 10, False);

  VpnCheckBox := TNewCheckBox.Create(VpnWarnPage);
  VpnCheckBox.Parent := VpnWarnPage.Surface;
  VpnCheckBox.Caption := 'Я понимаю возможные ограничения';
  VpnCheckBox.Width := VpnWarnPage.SurfaceWidth;
  VpnCheckBox.Top := VpnWarnCard.Top + VpnWarnCard.Height + ScaleY(14);
  VpnCheckBox.Font.Color := BrandColor('{#BrandTextColor}');
  VpnCheckBox.Font.Style := [fsBold];
  VpnCheckBox.OnClick := @VpnCheckChanged;
end;


procedure InitializeWizard;
begin
  ApplyWizardBranding;
  CreateVpnWarningPage;
end;
