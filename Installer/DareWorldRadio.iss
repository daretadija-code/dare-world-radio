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
#define MyAppVersion "4.6.1"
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
; 3.8.7: Default installer language is ALWAYS English on startup;
; user can switch to any of the 23 supported languages via the accessible Welcome page dropdown.
ShowLanguageDialog=no
LanguageDetectionMethod=none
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
Name: "swedish"; MessagesFile: "compiler:Languages\Swedish.isl"; LicenseFile: "Licenses\License_sv.txt"
Name: "dutch"; MessagesFile: "compiler:Languages\Dutch.isl"; LicenseFile: "Licenses\License_nl.txt"
Name: "czech"; MessagesFile: "compiler:Languages\Czech.isl"; LicenseFile: "Licenses\License_cs.txt"
Name: "hungarian"; MessagesFile: "compiler:Languages\Hungarian.isl"; LicenseFile: "Licenses\License_hu.txt"
Name: "ukrainian"; MessagesFile: "compiler:Languages\Ukrainian.isl"; LicenseFile: "Licenses\License_uk.txt"
Name: "danish"; MessagesFile: "compiler:Languages\Danish.isl"; LicenseFile: "Licenses\License_en.txt"

[CustomMessages]
; English (default)
english.InstallerLanguageLabel=Installer language:
english.LicenseAgreeButton=&I Agree
english.LicenseDeclinedTitle=License Terms Not Accepted
english.LicenseDeclinedConfirm=To install %1, you must accept the license terms.%n%nYou can return to the license terms to review them again, or cancel the installation.
english.LicenseDeclinedReturn=&Return to License Terms
english.LicenseDeclinedCancel=&Cancel Installation

; Swedish
swedish.InstallerLanguageLabel=Installationsspråk:
swedish.LicenseAgreeButton=&Jag godkänner
swedish.LicenseDeclinedTitle=Licensvillkoren godkändes inte
swedish.LicenseDeclinedConfirm=För att installera %1 måste du godkänna licensvillkoren.%n%nDu kan återgå till licensvillkoren eller avbryta installationen.
swedish.LicenseDeclinedReturn=&Återgå till licensvillkoren
swedish.LicenseDeclinedCancel=&Avbryt installationen

; Dutch
dutch.InstallerLanguageLabel=Installatietaal:
dutch.LicenseAgreeButton=&Ik ga akkoord
dutch.LicenseDeclinedTitle=Licentievoorwaarden niet geaccepteerd
dutch.LicenseDeclinedConfirm=Om %1 te installeren moet u de licentievoorwaarden accepteren.%n%nU kunt terugkeren naar de licentievoorwaarden of de installatie annuleren.
dutch.LicenseDeclinedReturn=&Terug naar licentievoorwaarden
dutch.LicenseDeclinedCancel=&Installatie annuleren

; Czech
czech.InstallerLanguageLabel=Jazyk instalace:
czech.LicenseAgreeButton=&Souhlasím
czech.LicenseDeclinedTitle=Licenční podmínky nebyly přijaty
czech.LicenseDeclinedConfirm=Pro instalaci %1 musíte přijmout licenční podmínky.%n%nMůžete se vrátit k licenčním podmínkám nebo instalaci zrušit.
czech.LicenseDeclinedReturn=&Zpět k licenčním podmínkám
czech.LicenseDeclinedCancel=&Zrušit instalaci

; Hungarian
hungarian.InstallerLanguageLabel=Telepítés nyelve:
hungarian.LicenseAgreeButton=&Elfogadom
hungarian.LicenseDeclinedTitle=A licencfeltételek nincsenek elfogadva
hungarian.LicenseDeclinedConfirm=A(z) %1 telepítéséhez el kell fogadnia a licencfeltételeket.%n%nVisszatérhet a licencfeltételekhez, vagy megszakíthatja a telepítést.
hungarian.LicenseDeclinedReturn=&Vissza a licencfeltételekhez
hungarian.LicenseDeclinedCancel=&Telepítés megszakítása

; Ukrainian
ukrainian.InstallerLanguageLabel=Мова встановлення:
ukrainian.LicenseAgreeButton=&Погоджуюся
ukrainian.LicenseDeclinedTitle=Умови ліцензії не прийнято
ukrainian.LicenseDeclinedConfirm=Щоб встановити %1, потрібно прийняти умови ліцензії.%n%nВи можете повернутися до умов ліцензії або скасувати встановлення.
ukrainian.LicenseDeclinedReturn=&Повернутися до ліцензії
ukrainian.LicenseDeclinedCancel=&Скасувати встановлення

; Serbian Latin
serbian_latin.InstallerLanguageLabel=Jezik instalacije:
serbian_latin.LicenseAgreeButton=&Prihvatam (I Agree)
serbian_latin.LicenseDeclinedTitle=Uslovi korišćenja nisu prihvaćeni
serbian_latin.LicenseDeclinedConfirm=Za instalaciju programa %1 potrebno je da prihvatite uslove korišćenja.%n%nMožete se vratiti na uslove korišćenja ili odustati od instalacije.
serbian_latin.LicenseDeclinedReturn=&Vrati se na uslove korišćenja
serbian_latin.LicenseDeclinedCancel=&Odustani od instalacije

; Serbian Cyrillic
serbian_cyrillic.InstallerLanguageLabel=Језик инсталације:
serbian_cyrillic.LicenseAgreeButton=&Прихватам (I Agree)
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
  SetArrayLength(LangCodes, 23);
  SetArrayLength(LangNativeNames, 23);

  LangCodes[0] := 'english';            LangNativeNames[0] := 'English';
  LangCodes[1] := 'serbian_latin';      LangNativeNames[1] := 'Srpski (latinica)';
  LangCodes[2] := 'serbian_cyrillic';   LangNativeNames[2] := 'Српски (ћирилица)';
  LangCodes[3] := 'swedish';            LangNativeNames[3] := 'Svenska';
  LangCodes[4] := 'german';             LangNativeNames[4] := 'Deutsch';
  LangCodes[5] := 'french';             LangNativeNames[5] := 'Français';
  LangCodes[6] := 'spanish';            LangNativeNames[6] := 'Español';
  LangCodes[7] := 'italian';            LangNativeNames[7] := 'Italiano';
  LangCodes[8] := 'dutch';              LangNativeNames[8] := 'Nederlands';
  LangCodes[9] := 'czech';              LangNativeNames[9] := 'Čeština';
  LangCodes[10] := 'hungarian';         LangNativeNames[10] := 'Magyar';
  LangCodes[11] := 'ukrainian';         LangNativeNames[11] := 'Українська';
  LangCodes[12] := 'russian';           LangNativeNames[12] := 'Русский';
  LangCodes[13] := 'croatian';          LangNativeNames[13] := 'Hrvatski';
  LangCodes[14] := 'bosnian';           LangNativeNames[14] := 'Bosanski';
  LangCodes[15] := 'slovenian';         LangNativeNames[15] := 'Slovenščina';
  LangCodes[16] := 'macedonian';        LangNativeNames[16] := 'Македонски';
  LangCodes[17] := 'chinese_simplified'; LangNativeNames[17] := '中文';
  LangCodes[18] := 'arabic';            LangNativeNames[18] := 'العربية';
  LangCodes[19] := 'japanese';          LangNativeNames[19] := '日本語';
  LangCodes[20] := 'portuguese';        LangNativeNames[20] := 'Português';
  LangCodes[21] := 'polish';            LangNativeNames[21] := 'Polski';
  LangCodes[22] := 'turkish';           LangNativeNames[22] := 'Türkçe';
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

  // 3.8.7: Remove mandatory license checkbox/radio buttons; user accepts directly via the "I Agree" button
  WizardForm.LicenseAcceptedRadio.Visible := False;
  WizardForm.LicenseAcceptedRadio.TabStop := False;
  WizardForm.LicenseNotAcceptedRadio.Visible := False;
  WizardForm.LicenseNotAcceptedRadio.TabStop := False;
  WizardForm.LicenseAcceptedRadio.Checked := True;
  WizardForm.LicenseMemo.Height := WizardForm.LicenseNotAcceptedRadio.Top + WizardForm.LicenseNotAcceptedRadio.Height - WizardForm.LicenseMemo.Top;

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

    CurrentIdx := 0; // Default English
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
    LicensePageVisited := True;
    WizardForm.LicenseAcceptedRadio.Checked := True;
    WizardForm.NextButton.Enabled := True;
    WizardForm.NextButton.Caption := CustomMessage('LicenseAgreeButton');
  end
  else if CurPageID <> wpReady then
  begin
    WizardForm.NextButton.Caption := SetupMessage(msgButtonNext);
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  if WizardSilent or LicenseAbortWithoutConfirm then
  begin
    Cancel := True;
    Confirm := False;
    Exit;
  end;

  if CurPageID = wpLicense then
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
      else if ActiveLanguage = 'swedish' then
        LangCode := 'sv'
      else if ActiveLanguage = 'dutch' then
        LangCode := 'nl'
      else if ActiveLanguage = 'czech' then
        LangCode := 'cs'
      else if ActiveLanguage = 'hungarian' then
        LangCode := 'hu'
      else if ActiveLanguage = 'ukrainian' then
        LangCode := 'uk'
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
