; ============================================================================
;  Better Steps Recorder – Installer (Inno Setup 7)
;
;  Bauen: installer\build-installer.ps1 (veröffentlicht die App und ruft ISCC auf)
;  Manuell: ISCC.exe /DAppVersion=1.2.3.4 /DSourceDir=<Pfad zur veröffentlichten App> BetterStepsRecorder.iss
;
;  Unbeaufsichtigte Installation (z. B. für die IT):
;    BetterStepsRecorder-Setup-x.y.z.exe /VERYSILENT /ALLUSERS /NORESTART
;    BetterStepsRecorder-Setup-x.y.z.exe /VERYSILENT /CURRENTUSER /TASKS="desktopicon,fileassoc"
; ============================================================================

#ifndef AppVersion
  #define AppVersion "0.0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "build\app"
#endif
#ifndef OutputDir
  #define OutputDir "output"
#endif
; Darstellung: "modern dynamic polar" passt sich automatisch an den hellen/dunklen Modus von Windows an
#ifndef WizardLook
  #define WizardLook "modern dynamic polar hidebevels"
#endif

#define AppName       "Better Steps Recorder"
#define AppExeName    "BetterStepsRecorder.exe"
#define AppGuid       "A330258C-04FC-4546-9362-9166C778AA13"
#define AppPublisher  "Better Steps Recorder Community"
#define ProjectUrl    "https://github.com/Mentaleak/BetterStepsRecorder"
#define AssocExt      ".bsr"
#define AssocProgId   "BetterStepsRecorder.Recording"

[Setup]
AppId={{{#AppGuid}}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#ProjectUrl}
AppSupportURL={#ProjectUrl}
AppComments=Arbeitsschritte mit Screenshots aufzeichnen und als PDF, Word, HTML oder ODT exportieren
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
VersionInfoCompany={#AppPublisher}

; 64-Bit-Installer für 64-Bit-Windows (läuft auch auf Windows on ARM)
SetupArchitecture=x64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763

; Installation "Nur für mich" (ohne Administratorrechte) oder "Für alle Benutzer"
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
UsedUserAreasWarning=no

DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=auto
DisableReadyPage=no

; Modernes Aussehen mit automatischem Dark Mode und eigenen Grafiken (alle DPI-Stufen)
WizardStyle={#WizardLook}
WizardResizable=yes
WizardImageFile=branding\wizard-202x386.png,branding\wizard-269x515.png,branding\wizard-336x643.png,branding\wizard-403x772.png,branding\wizard-430x824.png,branding\wizard-534x1022.png
WizardSmallImageFile=branding\wizard-small-58.png,branding\wizard-small-77.png,branding\wizard-small-97.png,branding\wizard-small-116.png,branding\wizard-small-124.png,branding\wizard-small-159.png
WizardImageBackColor=#1a1a2e
WizardImageBackColorDynamicDark=#1a1a2e
SetupIconFile=..\src\BetterStepsRecorder\stepsrecorder_r2p_icon.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}

; Laufende Instanz vor dem Update automatisch schließen
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes

Compression=lzma2/ultra64
SolidCompression=yes
OutputDir={#OutputDir}
OutputBaseFilename=BetterStepsRecorder-Setup-{#AppVersion}
SetupLogging=yes
ShowLanguageDialog=auto

#ifdef SignTool
SignTool={#SignTool}
SignedUninstaller=yes
  #define SignFlag " signonce"
#else
  #define SignFlag ""
#endif

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
de.WelcomeText=Better Steps Recorder zeichnet Ihre Arbeitsschritte samt Screenshots auf und macht daraus fertige Anleitungen.%n%n•  Klicks und Ziehvorgänge werden automatisch erfasst%n•  Screenshots markieren, hervorheben oder unkenntlich machen%n•  Export als PDF, Word (DOCX), HTML, ODT und mehr%n%nAlles Nötige ist enthalten – eine separate .NET-Installation ist nicht erforderlich.%n%nKlicken Sie auf „Weiter“, um fortzufahren.
en.WelcomeText=Better Steps Recorder records your work steps including screenshots and turns them into ready-to-use guides.%n%n•  Clicks and drag operations are captured automatically%n•  Mark, highlight or blur parts of screenshots%n•  Export to PDF, Word (DOCX), HTML, ODT and more%n%nEverything required is included – no separate .NET installation needed.%n%nClick Next to continue.
de.UpgradeNotice=Version %1 ist bereits installiert und wird auf %2 aktualisiert. Ihre Aufnahmen und Einstellungen bleiben erhalten.
en.UpgradeNotice=Version %1 is already installed and will be updated to %2. Your recordings and settings are kept.
de.AssocGroup=Dateizuordnung:
en.AssocGroup=File association:
de.AssocTask=.BSR-Aufnahmen per Doppelklick mit %1 öffnen
en.AssocTask=Open .BSR recordings with %1 on double-click
de.AssocDescription=Better Steps Recorder-Aufnahme
en.AssocDescription=Better Steps Recorder recording
de.ShortcutComment=Arbeitsschritte mit Screenshots aufzeichnen
en.ShortcutComment=Record work steps with screenshots
de.RemoveUserData=Sollen auch die Einstellungen und zwischengespeicherten Screenshots von Better Steps Recorder entfernt werden?%n%nIhre gespeicherten Aufnahmen (.BSR-Dateien) werden in keinem Fall gelöscht.
en.RemoveUserData=Do you also want to remove the Better Steps Recorder settings and cached screenshots?%n%nYour saved recordings (.BSR files) are never deleted.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "fileassoc"; Description: "{cm:AssocTask,{#AppName}}"; GroupDescription: "{cm:AssocGroup}"

[Files]
Source: "{#SourceDir}\{#AppExeName}"; DestDir: "{app}"; Flags: ignoreversion{#SignFlag}
Source: "{#SourceDir}\*"; Excludes: "\{#AppExeName}"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Comment: "{cm:ShortcutComment}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Comment: "{cm:ShortcutComment}"; Tasks: desktopicon

[Registry]
; Dateizuordnung .bsr → Better Steps Recorder (für den aktuellen Benutzer bzw. alle Benutzer)
Root: HKA; Subkey: "Software\Classes\{#AssocExt}"; ValueType: string; ValueName: ""; ValueData: "{#AssocProgId}"; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\{#AssocExt}\OpenWithProgids"; ValueType: string; ValueName: "{#AssocProgId}"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\{#AssocProgId}"; ValueType: string; ValueName: ""; ValueData: "{cm:AssocDescription}"; Flags: uninsdeletekey; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\{#AssocProgId}\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#AppExeName},0"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\{#AssocProgId}\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExeName}"" ""%1"""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExeName}"; Flags: uninsdeletekey; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExeName}\SupportedTypes"; ValueType: string; ValueName: "{#AssocExt}"; ValueData: ""; Tasks: fileassoc

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
const
  UninstallSubKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{#AppGuid}}_is1';

{ Liefert die bereits installierte Version (oder einen leeren String). }
function GetInstalledVersion(): String;
begin
  Result := '';
  if not RegQueryStringValue(HKLM64, UninstallSubKey, 'DisplayVersion', Result) then
    if not RegQueryStringValue(HKCU, UninstallSubKey, 'DisplayVersion', Result) then
      Result := '';
end;

procedure InitializeWizard();
var
  PrevVersion: String;
  Text: String;
begin
  Text := CustomMessage('WelcomeText');
  PrevVersion := GetInstalledVersion();
  if PrevVersion <> '' then
    Text := FmtMessage(CustomMessage('UpgradeNotice'), [PrevVersion, '{#AppVersion}']) + #13#10#13#10 + Text;
  WizardForm.WelcomeLabel2.Caption := Text;
end;

{ Beim Deinstallieren optional Einstellungen und Zwischenspeicher entfernen (nie die .BSR-Aufnahmen). }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    DataDir := ExpandConstant('{localappdata}\BetterStepsRecorder');
    if DirExists(DataDir) and not UninstallSilent() then
    begin
      if SuppressibleMsgBox(CustomMessage('RemoveUserData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
        DelTree(DataDir, True, True, True);
    end;
  end;
end;
