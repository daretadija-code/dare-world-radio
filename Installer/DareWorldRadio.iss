; Dare World Radio — Original software by Darko Tadić – Dare
; Copyright (C) 2026 Darko Tadić – Dare
; SPDX-License-Identifier: GPL-3.0-only
; Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

; Dare World Radio 2.7.0 — Inno Setup 6 Script
; Author: Darko Tadić (dare.tadija@gmail.com | https://t.me/Dare988)
; - Automatically detects Windows OS UI language on first install (with English fallback for unsupported languages)
; - Provides an accessible manual language switcher on the Welcome page with all 17 languages in native script
; - License decline shows an accessible confirmation dialog with "Return to License Terms" and "Cancel Installation"
; - Subsequent automatic updates (small and major) execute 100% silently via /VERYSILENT /AUTOUPDATE=1 (zero wizard)

#define MyAppName "Dare World Radio"
#define MyAppVersion "3.8.3"
#define MyAppPublisher "Darko Tadić – Dare"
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
AppCopyright=Copyright © 2026 Darko Tadić – Dare (GNU GPL-3.0-only)
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
UsePreviousAppDir=yes
UsePreviousLanguage=no
UsePreviousGroup=yes
UsePreviousTasks=yes
DisableWelcomePage=no
DisableDirPage=no
DirExistsWarning=no
DisableProgramGroupPage=no
AllowNoIcons=yes
; Automatic Windows OS language detection with NO blocking upfront prompt;
; English is listed FIRST so unsupported Windows languages automatically fall back to English.
ShowLanguageDialog=no
LanguageDetectionMethod=uilanguage
OutputDir=.
OutputBaseFilename=Dare World Radio {#MyAppVersion} Setup
SetupIconFile=..\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName},0
UninstallDisplayName={#MyAppName} {#MyAppVersion}
Compression=lzma2/normal
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
MinVersion=10.0
CloseApplications=force
CloseApplicationsFilter=*.exe,*.dll
RestartApplications=no

[Languages]
; English MUST remain first so any unsupported Windows UI language automatically defaults to English
Name: "english"; MessagesFile: "compiler:Default.isl"; LicenseFile: "Licenses\License_en.txt"
Name: "serbian_latin"; MessagesFile: "Languages\SerbianLatin.isl"; LicenseFile: "Licenses\License_sr-Latn.txt"
Name: "serbian_cyrillic"; MessagesFile: "Languages\SerbianCyrillic.isl"; LicenseFile: "Licenses\License_sr-Cyrl.txt"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"; LicenseFile: "Licenses\License_de.txt"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"; LicenseFile: "Licenses\License_fr.txt"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"; LicenseFile: "Licenses\License_es.txt"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"; LicenseFile: "Licenses\License_it.txt"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"; LicenseFile: "Licenses\License_ru.txt"
Name: "croatian"; MessagesFile: "Languages\Croatian.isl"; LicenseFile: "Licenses\License_hr.txt"
Name: "bosnian"; MessagesFile: "Languages\Bosnian.isl"; LicenseFile: "Licenses\License_bs.txt"
Name: "slovenian"; MessagesFile: "compiler:Languages\Slovenian.isl"; LicenseFile: "Licenses\License_sl.txt"
Name: "macedonian"; MessagesFile: "Languages\Macedonian.isl"; LicenseFile: "Licenses\License_mk.txt"
Name: "chinese_simplified"; MessagesFile: "Languages\ChineseSimplified.isl"; LicenseFile: "Licenses\License_zh-CN.txt"
Name: "arabic"; MessagesFile: "compiler:Languages\Arabic.isl"; LicenseFile: "Licenses\License_ar.txt"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"; LicenseFile: "Licenses\License_ja.txt"
Name: "portuguese"; MessagesFile: "compiler:Languages\Portuguese.isl"; LicenseFile: "Licenses\License_pt.txt"
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"; LicenseFile: "Licenses\License_pl.txt"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"; LicenseFile: "Licenses\License_tr.txt"
Name: "danish"; MessagesFile: "compiler:Languages\Danish.isl"; LicenseFile: "Licenses\License_en.txt"

[CustomMessages]
; English
english.InstallerLanguageLabel=Installer language:
english.LicenseDeclinedTitle=License Terms Not Accepted
english.LicenseDeclinedConfirm=To install %1, you must accept the license terms.%n%nYou can return to the license terms to review them again, or cancel the installation.
english.LicenseDeclinedReturn=&Return to License Terms
english.LicenseDeclinedCancel=&Cancel Installation

; Serbian Latin
serbian_latin.InstallerLanguageLabel=Jezik instalacije:
serbian_latin.LicenseDeclinedTitle=Uslovi korišćenja nisu prihvaćeni
serbian_latin.LicenseDeclinedConfirm=Za instalaciju programa %1 potrebno je da prihvatite uslove korišćenja.%n%nMožete se vratiti na uslove korišćenja ili odustati od instalacije.
serbian_latin.LicenseDeclinedReturn=&Vrati se na uslove korišćenja
serbian_latin.LicenseDeclinedCancel=&Odustani od instalacije

; Serbian Cyrillic
serbian_cyrillic.InstallerLanguageLabel=Језик инсталације:
serbian_cyrillic.LicenseDeclinedTitle=Услови коришћења нису прихваћени
serbian_cyrillic.LicenseDeclinedConfirm=За инсталацију програма %1 потребно је да прихватите услове коришћења.%n%nМожете се вратити на услове коришћења или одустати од инсталације.
serbian_cyrillic.LicenseDeclinedReturn=&Врати се на услове коришћења
serbian_cyrillic.LicenseDeclinedCancel=&Одустани од инсталације

; German
german.InstallerLanguageLabel=Installationssprache:
german.LicenseDeclinedTitle=Nutzungsbedingungen nicht akzeptiert
german.LicenseDeclinedConfirm=Um %1 zu installieren, müssen Sie die Nutzungsbedingungen akzeptieren.%n%nSie können zu den Nutzungsbedingungen zurückkehren oder die Installation abbrechen.
german.LicenseDeclinedReturn=&Zurück zu den Nutzungsbedingungen
german.LicenseDeclinedCancel=&Installation abbrechen

; French
french.InstallerLanguageLabel=Langue d'installation :
french.LicenseDeclinedTitle=Conditions d'utilisation non acceptées
french.LicenseDeclinedConfirm=Pour installer %1, vous devez accepter les conditions d'utilisation.%n%nVous pouvez revenir aux conditions d'utilisation ou annuler l'installation.
french.LicenseDeclinedReturn=&Revenir aux conditions d'utilisation
french.LicenseDeclinedCancel=&Annuler l'installation

; Spanish
spanish.InstallerLanguageLabel=Idioma de instalación:
spanish.LicenseDeclinedTitle=Términos de uso no aceptados
spanish.LicenseDeclinedConfirm=Para instalar %1, debe aceptar los términos de uso.%n%nPuede volver a los términos de uso o cancelar la instalación.
spanish.LicenseDeclinedReturn=&Volver a los términos de uso
spanish.LicenseDeclinedCancel=&Cancelar la instalación

; Italian
italian.InstallerLanguageLabel=Lingua di installazione:
italian.LicenseDeclinedTitle=Condizioni d'uso non accettate
italian.LicenseDeclinedConfirm=Per installare %1 è necessario accettare le condizioni d'uso.%n%nPuoi tornare alle condizioni d'uso oppure annullare l'installazione.
italian.LicenseDeclinedReturn=&Torna alle condizioni d'uso
italian.LicenseDeclinedCancel=&Annulla installazione

; Russian
russian.InstallerLanguageLabel=Язык установки:
russian.LicenseDeclinedTitle=Условия использования не приняты
russian.LicenseDeclinedConfirm=Для установки %1 необходимо принять условия использования.%n%nВы можете вернуться к условиям использования или отменить установку.
russian.LicenseDeclinedReturn=&Вернуться к условиям использования
russian.LicenseDeclinedCancel=&Отменить установку

; Croatian
croatian.InstallerLanguageLabel=Jezik instalacije:
croatian.LicenseDeclinedTitle=Uvjeti korištenja nisu prihvaćeni
croatian.LicenseDeclinedConfirm=Za instalaciju programa %1 morate prihvatiti uvjete korištenja.%n%nMožete se vratiti na uvjete korištenja ili odustati od instalacije.
croatian.LicenseDeclinedReturn=&Vrati se na uvjete korištenja
croatian.LicenseDeclinedCancel=&Odustani od instalacije

; Bosnian
bosnian.InstallerLanguageLabel=Jezik instalacije:
bosnian.LicenseDeclinedTitle=Uslovi korištenja nisu prihvaćeni
bosnian.LicenseDeclinedConfirm=Za instalaciju programa %1 potrebno je prihvatiti uslove korištenja.%n%nMožete se vratiti na uslove korištenja ili odustati od instalacije.
bosnian.LicenseDeclinedReturn=&Vrati se na uslove korištenja
bosnian.LicenseDeclinedCancel=&Odustani od instalacije

; Slovenian
slovenian.InstallerLanguageLabel=Jezik namestitve:
slovenian.LicenseDeclinedTitle=Pogoji uporabe niso sprejeti
slovenian.LicenseDeclinedConfirm=Za namestitev programa %1 morate sprejeti pogoje uporabe.%n%nLahko se vrnete na pogoje uporabe ali prekličete namestitev.
slovenian.LicenseDeclinedReturn=&Vrni se na pogoje uporabe
slovenian.LicenseDeclinedCancel=&Prekliči namestitev

; Macedonian
macedonian.InstallerLanguageLabel=Јазик на инсталацијата:
macedonian.LicenseDeclinedTitle=Условите за користење не се прифатени
macedonian.LicenseDeclinedConfirm=За да го инсталирате %1, мора да ги прифатите условите за користење.%n%nМожете да се вратите на условите за користење или да се откажете од инсталацијата.
macedonian.LicenseDeclinedReturn=&Врати се на условите за користење
macedonian.LicenseDeclinedCancel=&Откажи ја инсталацијата

; Chinese Simplified
chinese_simplified.InstallerLanguageLabel=安装语言：
chinese_simplified.LicenseDeclinedTitle=未接受使用条款
chinese_simplified.LicenseDeclinedConfirm=要安装 %1，您必须接受许可使用条款。%n%n您可以返回使用条款重新查看，或取消安装。
chinese_simplified.LicenseDeclinedReturn=返回使用条款(&R)
chinese_simplified.LicenseDeclinedCancel=取消安装(&C)

; Arabic
arabic.InstallerLanguageLabel=لغة التثبيت:
arabic.LicenseDeclinedTitle=لم تتم الموافقة على شروط الاستخدام
arabic.LicenseDeclinedConfirm=لتثبيت %1، يجب الموافقة على شروط الاستخدام.%n%nيمكنك العودة إلى شروط الاستخدام لمراجعتها أو إلغاء التثبيت.
arabic.LicenseDeclinedReturn=&العودة إلى شروط الاستخدام
arabic.LicenseDeclinedCancel=&إلغاء التثبيت

; Japanese
japanese.InstallerLanguageLabel=インストール言語:
japanese.LicenseDeclinedTitle=利用規約に同意していません
japanese.LicenseDeclinedConfirm=%1 をインストールするには利用規約に同意する必要があります。%n%n利用規約に戻るか、インストールを中止できます。
japanese.LicenseDeclinedReturn=利用規約に戻る(&R)
japanese.LicenseDeclinedCancel=インストールを中止(&C)

; Portuguese
portuguese.InstallerLanguageLabel=Idioma de instalação:
portuguese.LicenseDeclinedTitle=Termos de uso não aceitos
portuguese.LicenseDeclinedConfirm=Para instalar o %1, você deve aceitar os termos de uso.%n%nVocê pode voltar aos termos de uso ou cancelar a instalação.
portuguese.LicenseDeclinedReturn=&Voltar aos termos de uso
portuguese.LicenseDeclinedCancel=&Cancelar instalação

; Polish
polish.InstallerLanguageLabel=Język instalacji:
polish.LicenseDeclinedTitle=Warunki korzystania nie zostały zaakceptowane
polish.LicenseDeclinedConfirm=Aby zainstalować %1, musisz zaakceptować warunki korzystania.%n%nMożesz wrócić do warunków korzystania lub anulować instalację.
polish.LicenseDeclinedReturn=&Wróć do warunków korzystania
polish.LicenseDeclinedCancel=&Anuluj instalację

; Turkish
turkish.InstallerLanguageLabel=Kurulum dili:
turkish.LicenseDeclinedTitle=Kullanım koşulları kabul edilmedi
turkish.LicenseDeclinedConfirm=%1 programını kurmak için kullanım koşullarını kabul etmeniz gerekir.%n%nKullanım koşullarına dönebilir veya kurulumdan vazgeçebilirsiniz.
turkish.LicenseDeclinedReturn=&Kullanım koşullarına dön
turkish.LicenseDeclinedCancel=&Kurulumu iptal et

; Danish (preserved)
danish.InstallerLanguageLabel=Installationssprog:
danish.LicenseDeclinedTitle=Licensbetingelser ikke accepteret
danish.LicenseDeclinedConfirm=For at installere %1 skal du acceptere licensbetingelserne.%n%nDu kan vende tilbage til licensbetingelserne eller annullere installationen.
danish.LicenseDeclinedReturn=&Vend tilbage til licensbetingelserne
danish.LicenseDeclinedCancel=&Annuller installationen

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[InstallDelete]
; Clean obsolete program binaries/caches on upgrade or reinstall (NEVER touches user data in %LOCALAPPDATA%\Dare World Radio)
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.deps.json"
Type: files; Name: "{app}\*.runtimeconfig.json"
Type: files; Name: "{app}\*.pdb"
Type: filesandordirs; Name: "{app}\libvlc"
Type: filesandordirs; Name: "{app}\runtimes"

[Files]
Source: "Staging\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "Licenses\*"; DestDir: "{app}\Licenses"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}\Licenses"; Flags: ignoreversion
Source: "..\COPYRIGHT"; DestDir: "{app}\Licenses"; Flags: ignoreversion
Source: "..\NOTICE"; DestDir: "{app}\Licenses"; Flags: ignoreversion
Source: "..\Documentation\Korisnicko_uputstvo.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\Documentation\Biblioteke_i_licence.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\CHANGELOG.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion

[UninstallDelete]
; Remove all application binaries, native libraries, caches, and bundled resources on uninstall.
; User data (%LOCALAPPDATA%\Dare World Radio: favorites, settings, database, history, recordings) is strictly preserved.
Type: filesandordirs; Name: "{app}\libvlc"
Type: filesandordirs; Name: "{app}\runtimes"
Type: filesandordirs; Name: "{app}\Resources"
Type: filesandordirs; Name: "{app}\Licenses"
Type: filesandordirs; Name: "{app}\Documentation"
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\{#MyAppExeName}"
Type: files; Name: "{app}\*.deps.json"
Type: files; Name: "{app}\*.runtimeconfig.json"
Type: files; Name: "{app}\*.pdb"
Type: files; Name: "{app}\*.tmp"
Type: files; Name: "{app}\*.bak"
Type: dirifempty; Name: "{app}"

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; IconIndex: 0
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; IconIndex: 0; Tasks: desktopicon
; Refresh existing Desktop shortcut icon during in-place upgrades even if desktopicon task was not re-toggled
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; IconIndex: 0; Check: ExistingDesktopShortcutNeedsRefresh

[Registry]
Root: HKCU; Subkey: "Software\Classes\dareworldradio"; ValueType: string; ValueName: ""; ValueData: "URL:Dare World Radio Station Link"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\dareworldradio"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\dareworldradio\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"",0"
Root: HKCU; Subkey: "Software\Classes\dareworldradio\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
procedure SHChangeNotify(wEventId: LongInt; uFlags: Cardinal; dwItem1, dwItem2: LongInt);
  external 'SHChangeNotify@shell32.dll stdcall';

const
  SHCNE_ASSOCCHANGED = $08000000;
  SHCNF_IDLIST = $0000;

function ExistingDesktopShortcutNeedsRefresh: Boolean;
begin
  Result := (not WizardIsTaskSelected('desktopicon')) and FileExists(ExpandConstant('{autodesktop}\{#MyAppName}.lnk'));
end;

var
  LicenseAbortWithoutConfirm: Boolean;
  LicensePageVisited: Boolean;
  SuppressLicenseClick: Boolean;
  LangCombo: TNewComboBox;
  LangLabel: TNewStaticText;
  LangCodes: array of string;
  LangNativeNames: array of string;
  SuppressLangChange: Boolean;

function IsDareWorldRadioRunning: Boolean;
var
  ResultCode: Integer;
begin
  Result := False;
  if Exec(ExpandConstant('{cmd}'), '/C tasklist /FI "IMAGENAME eq {#MyAppExeName}" /NH 2>NUL | find /I "{#MyAppExeName}" >NUL', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    Result := (ResultCode = 0);
  end;
end;

procedure StopRunningDareWorldRadio;
var
  ResultCode, Attempt: Integer;
begin
  if not IsDareWorldRadioRunning then
    Exit;

  // 1. Request clean graceful exit first so settings and recordings are saved cleanly
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM "{#MyAppExeName}"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  for Attempt := 1 to 10 do
  begin
    Sleep(200);
    if not IsDareWorldRadioRunning then
    begin
      Sleep(300);
      Exit;
    end;
  end;

  // 2. Force-terminate any lingering hidden tray or LibVLC-blocked process so no DLL handles remain locked
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /T /IM "{#MyAppExeName}"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  for Attempt := 1 to 15 do
  begin
    Sleep(200);
    if not IsDareWorldRadioRunning then
    begin
      Sleep(400);
      Exit;
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunningDareWorldRadio;
  Result := '';
end;

function InitializeUninstall: Boolean;
begin
  StopRunningDareWorldRadio;
  Result := True;
end;

function HasCommandLineSwitch(SwitchPrefix: string): Boolean;
var
  I: Integer;
  Param: string;
begin
  Result := False;
  for I := 1 to ParamCount do
  begin
    Param := UpperCase(ParamStr(I));
    if Pos(UpperCase(SwitchPrefix), Param) = 1 then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function DetectOptimalInnoLanguageFromWindowsUI: string;
var
  UILang, PrimaryLang: Word;
begin
  UILang := GetUILanguage;
  PrimaryLang := UILang and $03FF;

  // Regional Serbian Latin vs Cyrillic & Bosnian / Croatian exact LANGID handling
  if (UILang = $0C1A) or (UILang = $1C1A) or (UILang = $281A) or (UILang = $301A) then
    Result := 'serbian_cyrillic'
  else if (UILang = $081A) or (UILang = $181A) or (UILang = $241A) or (UILang = $2C1A) then
    Result := 'serbian_latin'
  else if (UILang = $141A) or (UILang = $201A) or (UILang = $781A) or (UILang = $641A) then
    Result := 'bosnian'
  else if (UILang = $041A) or (UILang = $101A) then
    Result := 'croatian'
  else
  begin
    case PrimaryLang of
      $09: Result := 'english';
      $07: Result := 'german';
      $0C: Result := 'french';
      $0A: Result := 'spanish';
      $10: Result := 'italian';
      $19: Result := 'russian';
      $24: Result := 'slovenian';
      $2F: Result := 'macedonian';
      $04: Result := 'chinese_simplified';
      $01: Result := 'arabic';
      $11: Result := 'japanese';
      $16: Result := 'portuguese';
      $15: Result := 'polish';
      $1F: Result := 'turkish';
      $06: Result := 'danish';
    else
      // Unsupported Windows language automatically falls back to English
      Result := 'english';
    end;
  end;
end;

function InitializeSetup: Boolean;
var
  DetectedLang, Params: string;
  ErrorCode: Integer;
begin
  Result := True;

  // On interactive launches without an explicit /LANG= parameter, ensure exact regional
  // Windows UI language match (including Serbian Latin/Cyrillic, Chinese, Arabic, Portuguese variants,
  // and automatic English fallback for unsupported OS languages).
  if (not WizardSilent) and (not HasCommandLineSwitch('/LANG=')) and (not HasCommandLineSwitch('/AUTOUPDATE')) then
  begin
    DetectedLang := DetectOptimalInnoLanguageFromWindowsUI;
    if CompareText(ActiveLanguage, DetectedLang) <> 0 then
    begin
      Params := '/LANG=' + DetectedLang;
      if ShellExec('', ExpandConstant('{srcexe}'), Params, '', SW_SHOWNORMAL, ewNoWait, ErrorCode) then
      begin
        Result := False;
        Exit;
      end;
    end;
  end;
end;

procedure InitLanguageList;
begin
  SetArrayLength(LangCodes, 18);
  SetArrayLength(LangNativeNames, 18);

  LangCodes[0] := 'serbian_latin';      LangNativeNames[0] := 'Srpski (latinica)';
  LangCodes[1] := 'serbian_cyrillic';   LangNativeNames[1] := 'Српски (ћирилица)';
  LangCodes[2] := 'english';            LangNativeNames[2] := 'English';
  LangCodes[3] := 'german';             LangNativeNames[3] := 'Deutsch';
  LangCodes[4] := 'french';             LangNativeNames[4] := 'Français';
  LangCodes[5] := 'spanish';            LangNativeNames[5] := 'Español';
  LangCodes[6] := 'italian';            LangNativeNames[6] := 'Italiano';
  LangCodes[7] := 'russian';            LangNativeNames[7] := 'Русский';
  LangCodes[8] := 'croatian';           LangNativeNames[8] := 'Hrvatski';
  LangCodes[9] := 'bosnian';            LangNativeNames[9] := 'Bosanski';
  LangCodes[10] := 'slovenian';         LangNativeNames[10] := 'Slovenščina';
  LangCodes[11] := 'macedonian';        LangNativeNames[11] := 'Македонски';
  LangCodes[12] := 'chinese_simplified'; LangNativeNames[12] := '中文';
  LangCodes[13] := 'arabic';            LangNativeNames[13] := 'العربية';
  LangCodes[14] := 'japanese';          LangNativeNames[14] := '日本語';
  LangCodes[15] := 'portuguese';        LangNativeNames[15] := 'Português';
  LangCodes[16] := 'polish';            LangNativeNames[16] := 'Polski';
  LangCodes[17] := 'turkish';           LangNativeNames[17] := 'Türkçe';
end;

procedure LangComboChange(Sender: TObject);
var
  SelectedLang: string;
  ErrorCode: Integer;
begin
  if SuppressLangChange or WizardSilent then
    Exit;
  if (LangCombo.ItemIndex < 0) or (LangCombo.ItemIndex >= GetArrayLength(LangCodes)) then
    Exit;

  SelectedLang := LangCodes[LangCombo.ItemIndex];
  if CompareText(SelectedLang, ActiveLanguage) = 0 then
    Exit;

  // Relaunch installer seamlessly in the newly chosen language so ALL steps,
  // buttons, messages, dialogs, license text, and RTL layout update completely.
  if ShellExec('', ExpandConstant('{srcexe}'), '/LANG=' + SelectedLang, '', SW_SHOWNORMAL, ewNoWait, ErrorCode) then
  begin
    LicenseAbortWithoutConfirm := True;
    WizardForm.Close;
  end;
end;

procedure AbortDueToDeclinedLicense;
begin
  LicenseAbortWithoutConfirm := True;
  WizardForm.Close;
end;

// Accessible confirmation dialog offering explicit "Return to License Terms" and "Cancel Installation" buttons.
// Fully keyboard-navigable (Tab, Enter, Space, Escape), mouse-clickable, and compatible with NVDA and JAWS.
function ShowLicenseDeclineConfirmationDialog: Boolean;
var
  Dlg: TSetupForm;
  MsgLabel: TNewStaticText;
  ReturnBtn, CancelInstallBtn: TNewButton;
begin
  Result := False; // False = return to license terms; True = cancel installation
  Dlg := CreateCustomForm(ScaleX(480), ScaleY(175), False, True);
  try
    Dlg.Caption := CustomMessage('LicenseDeclinedTitle');

    MsgLabel := TNewStaticText.Create(Dlg);
    MsgLabel.Parent := Dlg;
    MsgLabel.Left := ScaleX(18);
    MsgLabel.Top := ScaleY(16);
    MsgLabel.Width := Dlg.ClientWidth - ScaleX(36);
    MsgLabel.Height := ScaleY(92);
    MsgLabel.AutoSize := False;
    MsgLabel.WordWrap := True;
    MsgLabel.Caption := FmtMessage(CustomMessage('LicenseDeclinedConfirm'), ['{#MyAppName}']);

    ReturnBtn := TNewButton.Create(Dlg);
    ReturnBtn.Parent := Dlg;
    ReturnBtn.Caption := CustomMessage('LicenseDeclinedReturn');
    ReturnBtn.Width := ScaleX(218);
    ReturnBtn.Height := ScaleY(30);
    ReturnBtn.Left := ScaleX(18);
    ReturnBtn.Top := Dlg.ClientHeight - ScaleY(46);
    ReturnBtn.ModalResult := mrRetry;
    ReturnBtn.Default := True;
    ReturnBtn.Cancel := True;
    ReturnBtn.TabOrder := 0;

    CancelInstallBtn := TNewButton.Create(Dlg);
    CancelInstallBtn.Parent := Dlg;
    CancelInstallBtn.Caption := CustomMessage('LicenseDeclinedCancel');
    CancelInstallBtn.Width := ScaleX(208);
    CancelInstallBtn.Height := ScaleY(30);
    CancelInstallBtn.Left := Dlg.ClientWidth - ScaleX(226);
    CancelInstallBtn.Top := Dlg.ClientHeight - ScaleY(46);
    CancelInstallBtn.ModalResult := mrAbort;
    CancelInstallBtn.TabOrder := 1;

    Dlg.ActiveControl := ReturnBtn;
    Dlg.FlipAndCenterIfNeeded(True, WizardForm, False);
    Result := (Dlg.ShowModal = mrAbort);
  finally
    Dlg.Free;
  end;
end;

procedure LicenseAcceptedRadioClick(Sender: TObject);
begin
  if SuppressLicenseClick then
    Exit;
  WizardForm.NextButton.Enabled := WizardForm.LicenseAcceptedRadio.Checked;
end;

procedure LicenseNotAcceptedRadioClick(Sender: TObject);
begin
  if SuppressLicenseClick then
    Exit;

  WizardForm.NextButton.Enabled := False;

  if WizardSilent then
    Exit;

  if WizardForm.LicenseNotAcceptedRadio.Checked then
  begin
    if ShowLicenseDeclineConfirmationDialog then
    begin
      AbortDueToDeclinedLicense;
    end
    else
    begin
      // User chose "Return to License Terms": stay on license page and return focus cleanly
      SuppressLicenseClick := True;
      try
        WizardForm.LicenseNotAcceptedRadio.Checked := False;
        WizardForm.NextButton.Enabled := WizardForm.LicenseAcceptedRadio.Checked;
      finally
        SuppressLicenseClick := False;
      end;
      if WizardForm.LicenseAcceptedRadio.CanFocus then
        WizardForm.ActiveControl := WizardForm.LicenseAcceptedRadio;
    end;
  end;
end;

procedure InitializeWizard;
var
  I, CurrentIdx: Integer;
begin
  LicenseAbortWithoutConfirm := False;
  LicensePageVisited := False;
  SuppressLicenseClick := False;
  SuppressLangChange := True;

  WizardForm.LicenseAcceptedRadio.OnClick := @LicenseAcceptedRadioClick;
  WizardForm.LicenseNotAcceptedRadio.OnClick := @LicenseNotAcceptedRadioClick;

  if not WizardSilent then
  begin
    InitLanguageList;

    LangLabel := TNewStaticText.Create(WizardForm);
    LangLabel.Parent := WizardForm.WelcomePage;
    LangLabel.Caption := CustomMessage('InstallerLanguageLabel');
    LangLabel.Left := WizardForm.WelcomeLabel2.Left;
    LangLabel.Top := WizardForm.WelcomePage.ClientHeight - ScaleY(66);
    LangLabel.Width := WizardForm.WelcomeLabel2.Width;
    LangLabel.AutoSize := True;

    LangCombo := TNewComboBox.Create(WizardForm);
    LangCombo.Parent := WizardForm.WelcomePage;
    LangCombo.Style := csDropDownList;
    LangCombo.Left := WizardForm.WelcomeLabel2.Left;
    LangCombo.Top := LangLabel.Top + ScaleY(22);
    LangCombo.Width := ScaleX(260);
    LangCombo.TabStop := True;

    CurrentIdx := 2; // Default English
    for I := 0 to GetArrayLength(LangCodes) - 1 do
    begin
      LangCombo.Items.Add(LangNativeNames[I]);
      if CompareText(LangCodes[I], ActiveLanguage) = 0 then
        CurrentIdx := I;
    end;
    LangCombo.ItemIndex := CurrentIdx;
    LangLabel.FocusControl := LangCombo;
    LangCombo.OnChange := @LangComboChange;
  end;

  SuppressLangChange := False;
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
begin
  Result := True;
  if WizardSilent then
    Exit;

  if CurPageID = wpLicense then
  begin
    if not WizardForm.LicenseAcceptedRadio.Checked then
    begin
      Result := False;
      if ShowLicenseDeclineConfirmationDialog then
      begin
        AbortDueToDeclinedLicense;
      end;
    end;
  end;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  if WizardSilent or LicenseAbortWithoutConfirm then
  begin
    Cancel := True;
    Confirm := False;
    Exit;
  end;

  if (CurPageID = wpLicense) and (not WizardForm.LicenseAcceptedRadio.Checked) then
  begin
    Cancel := ShowLicenseDeclineConfirmationDialog;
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
      if ActiveLanguage = 'serbian_latin' then
        LangCode := 'sr-Latn'
      else if ActiveLanguage = 'serbian_cyrillic' then
        LangCode := 'sr-Cyrl'
      else if ActiveLanguage = 'english' then
        LangCode := 'en'
      else if ActiveLanguage = 'german' then
        LangCode := 'de'
      else if ActiveLanguage = 'french' then
        LangCode := 'fr'
      else if ActiveLanguage = 'spanish' then
        LangCode := 'es'
      else if ActiveLanguage = 'italian' then
        LangCode := 'it'
      else if ActiveLanguage = 'russian' then
        LangCode := 'ru'
      else if ActiveLanguage = 'croatian' then
        LangCode := 'hr'
      else if ActiveLanguage = 'bosnian' then
        LangCode := 'bs'
      else if ActiveLanguage = 'slovenian' then
        LangCode := 'sl'
      else if ActiveLanguage = 'macedonian' then
        LangCode := 'mk'
      else if ActiveLanguage = 'chinese_simplified' then
        LangCode := 'zh-CN'
      else if ActiveLanguage = 'arabic' then
        LangCode := 'ar'
      else if ActiveLanguage = 'japanese' then
        LangCode := 'ja'
      else if ActiveLanguage = 'portuguese' then
        LangCode := 'pt'
      else if ActiveLanguage = 'polish' then
        LangCode := 'pl'
      else if ActiveLanguage = 'turkish' then
        LangCode := 'tr'
      else
        LangCode := 'en';

      JsonContent := '{' + #13#10 + '  "LanguageCode": "' + LangCode + '"' + #13#10 + '}' + #13#10;
      SaveStringToFile(SettingsPath, JsonContent, False);
    end;

    // Notify Windows Explorer to immediately refresh Desktop, Start Menu, and Taskbar icon caches
    // so existing users upgrading to 3.8.3 immediately see the new icon without restarting Explorer.
    SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, 0, 0);
  end;
end;
