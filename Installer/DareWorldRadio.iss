; Dare World Radio 2.3.0 — Inno Setup 6 Script
; Author: Darko Tadić (dare.tadija@gmail.com | https://t.me/Dare988)
; Classic interactive wizard is preserved exclusively for first-time installation.
; Subsequent automatic updates (small and major) execute silently via /VERYSILENT /AUTOUPDATE=1.

#define MyAppName "Dare World Radio"
#define MyAppVersion "2.3.0"
#define MyAppPublisher "Darko Tadić"
#define MyAppURL "https://t.me/Dare988"
#define MyAppContact "dare.tadija@gmail.com"
#define MyAppExeName "DareWorldRadio.exe"

[Setup]
AppId={{8D6B4A31-5E10-4D2B-A9A5-1F7C20260100}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppContact={#MyAppContact}
AppCopyright=Copyright © 2026 Darko Tadić
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
UsePreviousAppDir=yes
UsePreviousLanguage=yes
UsePreviousGroup=yes
UsePreviousTasks=yes
DisableWelcomePage=no
DisableDirPage=no
DisableProgramGroupPage=no
AllowNoIcons=yes
ShowLanguageDialog=yes
LanguageDetectionMethod=uilanguage
OutputDir=.
OutputBaseFilename=Dare World Radio 2.3.0 Setup
SetupIconFile=..\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName} {#MyAppVersion}
Compression=lzma2/normal
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
MinVersion=10.0
CloseApplications=yes
CloseApplicationsFilter=*.exe,*.dll
RestartApplications=no

[Languages]
Name: "serbian_latin"; MessagesFile: "Languages\SerbianLatin.isl"; LicenseFile: "Licenses\License_sr-Latn.txt"
Name: "serbian_cyrillic"; MessagesFile: "Languages\SerbianCyrillic.isl"; LicenseFile: "Licenses\License_sr-Cyrl.txt"
Name: "croatian"; MessagesFile: "Languages\Croatian.isl"; LicenseFile: "Licenses\License_hr.txt"
Name: "bosnian"; MessagesFile: "Languages\Bosnian.isl"; LicenseFile: "Licenses\License_bs.txt"
Name: "macedonian"; MessagesFile: "Languages\Macedonian.isl"; LicenseFile: "Licenses\License_mk.txt"
Name: "english"; MessagesFile: "compiler:Default.isl"; LicenseFile: "Licenses\License_en.txt"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"; LicenseFile: "Licenses\License_ru.txt"
Name: "danish"; MessagesFile: "compiler:Languages\Danish.isl"; LicenseFile: "Licenses\License_en.txt"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"; LicenseFile: "Licenses\License_de.txt"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"; LicenseFile: "Licenses\License_fr.txt"
Name: "slovenian"; MessagesFile: "compiler:Languages\Slovenian.isl"; LicenseFile: "Licenses\License_sr-Latn.txt"

[CustomMessages]
english.LicenseDeclinedTitle=License Not Accepted
english.LicenseDeclinedConfirm=Installation of %1 cannot continue without accepting the license agreement.%n%nDo you want to cancel the installation?
english.LicenseDeclinedAbort=Installation of %1 cannot continue without accepting the license agreement.%n%nSetup will now exit.
russian.LicenseDeclinedTitle=Лицензия не принята
russian.LicenseDeclinedConfirm=Установка программы %1 не может быть продолжена без принятия условий лицензии.%n%nВы хотите прервать установку?
russian.LicenseDeclinedAbort=Установка программы %1 не может быть продолжена без принятия условий лицензии.%n%nУстановка будет прекращена.
danish.LicenseDeclinedTitle=Licens ikke accepteret
danish.LicenseDeclinedConfirm=Installationen af %1 kan ikke fortsætte uden accept af licensbetingelserne.%n%nVil du afbryde installationen?
danish.LicenseDeclinedAbort=Installationen af %1 kan ikke fortsætte uden accept af licensbetingelserne.%n%nInstallationen afsluttes nu.
german.LicenseDeclinedTitle=Lizenz nicht akzeptiert
german.LicenseDeclinedConfirm=Die Installation von %1 kann ohne Zustimmung zu den Lizenzbedingungen nicht fortgesetzt werden.%n%nMöchten Sie die Installation abbrechen?
german.LicenseDeclinedAbort=Die Installation von %1 kann ohne Zustimmung zu den Lizenzbedingungen nicht fortgesetzt werden.%n%nDie Installation wird nun beendet.
french.LicenseDeclinedTitle=Licence non acceptée
french.LicenseDeclinedConfirm=L'installation de %1 ne peut pas continuer sans accepter les termes de la licence.%n%nVoulez-vous annuler l'installation ?
french.LicenseDeclinedAbort=L'installation de %1 ne peut pas continuer sans accepter les termes de la licence.%n%nL'installation va maintenant se fermer.
slovenian.LicenseDeclinedTitle=Licenca ni sprejeta
slovenian.LicenseDeclinedConfirm=Namestitve programa %1 ni mogoče nadaljevati brez sprejema licenčnih pogojev.%n%nAli želite prekiniti namestitev?
slovenian.LicenseDeclinedAbort=Namestitve programa %1 ni mogoče nadaljevati brez sprejema licenčnih pogojev.%n%nNamestitev bo zdaj prekinjena.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "Staging\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "Licenses\*"; DestDir: "{app}\Licenses"; Flags: ignoreversion
Source: "..\Documentation\Korisnicko_uputstvo.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\Documentation\Biblioteke_i_licence.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\CHANGELOG.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
var
  LicenseAbortWithoutConfirm: Boolean;
  LicensePageVisited: Boolean;
  SuppressLicenseClick: Boolean;

procedure AbortDueToDeclinedLicense;
begin
  LicenseAbortWithoutConfirm := True;
  WizardForm.Close;
end;

procedure LicenseAcceptedRadioClick(Sender: TObject);
begin
  if SuppressLicenseClick then
    Exit;
  WizardForm.NextButton.Enabled := WizardForm.LicenseAcceptedRadio.Checked;
end;

procedure LicenseNotAcceptedRadioClick(Sender: TObject);
var
  Msg: string;
begin
  if SuppressLicenseClick then
    Exit;

  WizardForm.NextButton.Enabled := False;

  if WizardSilent then
    Exit;

  if WizardForm.LicenseNotAcceptedRadio.Checked then
  begin
    Msg := FmtMessage(CustomMessage('LicenseDeclinedConfirm'), ['{#MyAppName}']);
    if MsgBox(Msg, mbConfirmation, MB_YESNO) = IDYES then
    begin
      AbortDueToDeclinedLicense;
    end;
  end;
end;

procedure InitializeWizard;
begin
  LicenseAbortWithoutConfirm := False;
  LicensePageVisited := False;
  SuppressLicenseClick := False;

  WizardForm.LicenseAcceptedRadio.OnClick := @LicenseAcceptedRadioClick;
  WizardForm.LicenseNotAcceptedRadio.OnClick := @LicenseNotAcceptedRadioClick;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if WizardSilent then
    Exit;

  if CurPageID = wpLicense then
  begin
    if not LicensePageVisited then
    begin
      LicensePageVisited := True;
      SuppressLicenseClick := True;
      try
        WizardForm.LicenseAcceptedRadio.Checked := False;
        WizardForm.LicenseNotAcceptedRadio.Checked := False;
        WizardForm.LicenseAcceptedRadio.TabStop := True;
        WizardForm.LicenseNotAcceptedRadio.TabStop := True;
        WizardForm.NextButton.Enabled := False;
      finally
        SuppressLicenseClick := False;
      end;
    end
    else
    begin
      WizardForm.NextButton.Enabled := WizardForm.LicenseAcceptedRadio.Checked;
    end;
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Msg: string;
begin
  Result := True;
  if WizardSilent then
    Exit;

  if CurPageID = wpLicense then
  begin
    if not WizardForm.LicenseAcceptedRadio.Checked then
    begin
      Msg := FmtMessage(CustomMessage('LicenseDeclinedAbort'), ['{#MyAppName}']);
      MsgBox(Msg, mbError, MB_OK);
      Result := False;
      AbortDueToDeclinedLicense;
    end;
  end;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
var
  Msg: string;
begin
  if WizardSilent then
  begin
    Cancel := True;
    Confirm := False;
    Exit;
  end;

  if LicenseAbortWithoutConfirm then
  begin
    Cancel := True;
    Confirm := False;
    Exit;
  end;

  if (CurPageID = wpLicense) and (not WizardForm.LicenseAcceptedRadio.Checked) then
  begin
    Msg := FmtMessage(CustomMessage('LicenseDeclinedAbort'), ['{#MyAppName}']);
    MsgBox(Msg, mbInformation, MB_OK);
    Cancel := True;
    Confirm := False;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  DataDir, SettingsPath, LangCode, JsonContent: string;
begin
  if CurStep = ssPostInstall then
  begin
    DataDir := ExpandConstant('{localappdata}\Dare World Radio');
    SettingsPath := DataDir + '\settings.json';
    // Only seed initial language on a fresh install; preserve existing user settings on upgrade
    if not FileExists(SettingsPath) then
    begin
      ForceDirectories(DataDir);
      if ActiveLanguage = 'serbian_cyrillic' then
        LangCode := 'sr-Cyrl'
      else if ActiveLanguage = 'croatian' then
        LangCode := 'hr'
      else if ActiveLanguage = 'bosnian' then
        LangCode := 'bs'
      else if ActiveLanguage = 'macedonian' then
        LangCode := 'sr-Cyrl'
      else if ActiveLanguage = 'english' then
        LangCode := 'en'
      else if ActiveLanguage = 'russian' then
        LangCode := 'ru'
      else if ActiveLanguage = 'german' then
        LangCode := 'de'
      else if ActiveLanguage = 'french' then
        LangCode := 'fr'
      else
        LangCode := 'sr-Latn';

      JsonContent := '{' + #13#10 + '  "LanguageCode": "' + LangCode + '"' + #13#10 + '}' + #13#10;
      SaveStringToFile(SettingsPath, JsonContent, False);
    end;
  end;
end;
