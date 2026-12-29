; The installer: for all users, into Program Files, where only administrators can write. That is what keeps the elevated helper safe.
; scripts/release.ps1 compiles it and gives it these:
;   App        the folder of the publish
;   Version    such as 1.2.3
;   Processor  what the programs are for: x64 or arm64
;   Terms      the text the user agrees to
;   Output     the folder and the name of the installer
;   List       where to list what was put into it
;   Signed     there when the compiler has a sign tool named "sign"

#define Name "WinContextMenuEditor"
#define Exe Name + ".exe"
#define Page "https://github.com/Qyperion/WinContextMenuEditor"
; Never to be changed: by it Windows and the next installer find the app again.
#define Id "{7E0C1F5B-3C0E-4C57-9B0B-6B1B2D8E4A61}"
; The edition for the other computers.
#define Other Processor == "arm64" ? "x64" : "arm64"

[Setup]
AppId={{#Id}
AppName={#Name}
AppVersion={#Version}
AppVerName={#Name}
AppPublisher=Qyperion
AppPublisherURL={#Page}
AppSupportURL={#Page}/issues
AppUpdatesURL={#Page}/releases
AppCopyright=Copyright © 2026 Qyperion
VersionInfoVersion={#Version}
DefaultDirName={autopf}\{#Name}
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=admin
MinVersion=10.0.22000
; Inno Setup has no installer of its own for ARM64. That for x64 runs there too, and finds the same folder and the same registry, so one edition takes the place of
; the other. Which computer an edition is for is decided in InitializeSetup.
SetupArchitecture=x64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile={#Terms}
SetupIconFile={#SourcePath}\..\src\Desktop\app.ico
UninstallDisplayIcon={app}\{#Exe}
WizardStyle=modern dynamic
; That of Windows is taken without a question, and the first one below where there is none for it.
ShowLanguageDialog=no
Compression=lzma2/max
SolidCompression=yes
OutputDir={#ExtractFileDir(Output)}
OutputBaseFilename={#ExtractFileName(Output)}
OutputManifestFile={#List}
; The window is asked to close, which it does unless something in it is not saved, and so is the helper. The icon in the notification area
; is ended before that, and started again below.
CloseApplications=yes
RestartApplications=no
#ifdef Signed
SignTool=sign
#endif

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "uk"; MessagesFile: "compiler:Languages\Ukrainian.isl"
Name: "zh"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[CustomMessages]
en.StillOpen=%1 is still open. Close it to go on.
uk.StillOpen=%1 ще працює. Закрийте програму, щоб продовжити.
zh.StillOpen=%1 仍处于打开状态。请关闭它以继续。
fr.StillOpen=%1 est encore en cours d’exécution. Fermez l’application pour continuer.
de.StillOpen=%1 ist noch geöffnet. Schließen Sie die App, um fortzufahren.
it.StillOpen=%1 è ancora aperto. Chiudilo per continuare.
ja.StillOpen=%1 がまだ開いています。続行するには、アプリを閉じてください。
pl.StillOpen=Aplikacja %1 jest nadal otwarta. Zamknij ją, aby kontynuować.
pt.StillOpen=O %1 ainda está aberto. Feche-o para continuar.
ru.StillOpen=Приложение %1 еще открыто. Закройте его, чтобы продолжить.
es.StillOpen=%1 sigue abierto. Ciérrelo para continuar.
tr.StillOpen=%1 hâlâ açık. Devam etmek için onu kapatın.
en.OtherProcessor=This installer is not for the processor of this computer. Download this file instead:%n%n%1%n%n%2
uk.OtherProcessor=Цей інсталятор не для процесора цього комп’ютера. Завантажте натомість цей файл:%n%n%1%n%n%2
zh.OtherProcessor=此安装程序不适用于这台计算机的处理器。请改为下载以下文件：%n%n%1%n%n%2
fr.OtherProcessor=Ce programme d’installation ne convient pas au processeur de cet ordinateur. Téléchargez plutôt ce fichier :%n%n%1%n%n%2
de.OtherProcessor=Dieses Installationsprogramm ist nicht für den Prozessor dieses Computers bestimmt. Laden Sie stattdessen diese Datei herunter:%n%n%1%n%n%2
it.OtherProcessor=Questo programma di installazione non è adatto al processore di questo computer. Scarica invece questo file:%n%n%1%n%n%2
ja.OtherProcessor=このインストーラーは、このコンピューターのプロセッサには対応していません。代わりに次のファイルをダウンロードしてください。%n%n%1%n%n%2
pl.OtherProcessor=Ten instalator nie jest przeznaczony dla procesora tego komputera. Pobierz zamiast niego ten plik:%n%n%1%n%n%2
pt.OtherProcessor=Este instalador não é para o processador deste computador. Em vez dele, baixe este arquivo:%n%n%1%n%n%2
ru.OtherProcessor=Этот установщик не подходит для процессора этого компьютера. Скачайте вместо него этот файл:%n%n%1%n%n%2
es.OtherProcessor=Este instalador no es para el procesador de este equipo. Descargue en su lugar este archivo:%n%n%1%n%n%2
tr.OtherProcessor=Bu yükleyici, bu bilgisayarın işlemcisi için değil. Bunun yerine şu dosyayı indirin:%n%n%1%n%n%2

[Messages]
; That of Inno Setup says nothing of a window that waits for an answer.
en.ErrorCloseApplications={#Name} is still open. If its window asks about something that is not saved, answer it there, then try again.
uk.ErrorCloseApplications={#Name} ще працює. Якщо вікно програми питає про незбережене, дайте відповідь у ньому, а потім спробуйте знову.
zh.ErrorCloseApplications={#Name} 仍处于打开状态。如果它的窗口询问如何处理未保存的内容，请先在该窗口中作答，然后重试。
fr.ErrorCloseApplications={#Name} est encore en cours d’exécution. Si sa fenêtre vous pose une question sur quelque chose qui n’est pas enregistré, répondez-y, puis réessayez.
de.ErrorCloseApplications={#Name} ist noch geöffnet. Falls das Fenster der App nach etwas fragt, das nicht gespeichert ist, antworten Sie dort, und versuchen Sie es dann erneut.
it.ErrorCloseApplications={#Name} è ancora aperto. Se la sua finestra chiede che cosa fare dei dati non salvati, rispondi lì e poi riprova.
ja.ErrorCloseApplications={#Name} がまだ開いています。保存していない内容についての確認がウィンドウに表示されている場合は、そこで応答してから、もう一度試してください。
pl.ErrorCloseApplications=Aplikacja {#Name} jest nadal otwarta. Jeśli jej okno pyta o coś, co nie zostało zapisane, odpowiedz w nim, a potem spróbuj ponownie.
pt.ErrorCloseApplications=O {#Name} ainda está aberto. Se a janela dele perguntar sobre algo que não foi salvo, responda nela e depois tente novamente.
ru.ErrorCloseApplications=Приложение {#Name} еще открыто. Если его окно спрашивает о несохраненных данных, ответьте на вопрос, а затем повторите попытку.
es.ErrorCloseApplications={#Name} sigue abierto. Si la ventana del programa pregunta por algo sin guardar, responda en ella y vuelva a intentarlo.
tr.ErrorCloseApplications={#Name} hâlâ açık. Penceresi kaydedilmemiş bir şey hakkında soru soruyorsa orada yanıtlayın, ardından yeniden deneyin.

[InstallDelete]
; What a newer version no longer has must not be taken for a part of it. This is the first thing that is done to the old version.
Type: filesandordirs; Name: "{app}\ModernMenu"; Check: CanReplace
Type: filesandordirs; Name: "{app}\licenses"; Check: CanReplace

[Files]
Source: "{#App}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\{#Name}"; Filename: "{app}\{#Exe}"

[Run]
Filename: "{app}\{#Exe}"; Parameters: "--icon"; Flags: nowait runasoriginaluser; Check: WasIconThere
; As the user, not as the administrator who gave the rights: the window never runs with them.
Filename: "{app}\{#Exe}"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
const
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#Id}_is1';
  SecondsToEnd = 30;
  SecondsToReplace = 5;

var
  IconWasThere: Boolean;
  IsInstalled: Boolean;
  IsGivenUp: Boolean;
  InstalledExe: String;

{ ArchitecturesAllowed would say only that this version of Windows is not supported, as it does of one that is too old. The address is shown and not opened: this program has
  administrator rights, and a browser must not get them. }
function InitializeSetup: Boolean;
begin
  Result := IsArm64 = ('{#Processor}' = 'arm64');
  if not Result then
    SuppressibleMsgBox(FmtMessage(CustomMessage('OtherProcessor'), ['{#Name}-{#Version}-{#Other}-setup.exe', '{#Page}/releases/tag/v{#Version}']), mbCriticalError, MB_OK, IDOK);
end;

procedure RunApp(Parameters: String);
var
  ExitCode: Integer;
begin
  Exec(ExpandConstant('{app}\{#Exe}'), Parameters, '', SW_HIDE, ewWaitUntilTerminated, ExitCode);
end;

{ Called before the app is asked to close, and once more when the user goes back a page: the icon has ended by then. }
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  IconWasThere := IconWasThere or (FindWindowByClassName('{#Name}.Icon') <> 0);
  InstalledExe := ExpandConstant('{app}\{#Exe}');

  { Nobody but the app can end the icon of somebody else who is signed in too. A version without an icon does not know this and would open its
    window; it has no picture for the notifications either. }
  if FileExists(ExpandConstant('{app}\Notification.png')) then
    RunApp('--end-icon');
  Result := '';
end;

function WasIconThere: Boolean;
begin
  Result := IconWasThere;
end;

{ Given up or failed, the installer leaves the old version as it was, with its icon. }
procedure DeinitializeSetup;
var
  ExitCode: Integer;
begin
  if IconWasThere and not IsInstalled and FileExists(InstalledExe) then
    ExecAsOriginalUser(InstalledExe, '--icon', '', SW_HIDE, ewNoWait, ExitCode);
end;

{ Windows starts the app to uninstall it, not this program: only the app can clean up for the user, who is somebody else than the
  administrator when another account gives the rights. The app then starts this program. }
procedure CurStepChanged(CurStep: TSetupStep);
var
  App: String;
begin
  if CurStep = ssPostInstall then
  begin
    IsInstalled := True;
    App := '"' + ExpandConstant('{app}\{#Exe}') + '"';
    RegWriteStringValue(HKA, UninstallKey, 'UninstallString', App + ' --uninstall');
    RegWriteStringValue(HKA, UninstallKey, 'QuietUninstallString', App + ' --uninstall --quiet');
  end;
end;

function IsStartedByApp: Boolean;
begin
  Result := ExpandConstant('{param:FROMAPP|0}') = '1';
end;

{ Nobody can write to the file of a program that runs. }
function IsInUse(FileName: String): Boolean;
begin
  Result := False;
  if FileExists(FileName) then
  begin
    try
      TFileStream.Create(FileName, fmOpenReadWrite or fmShareExclusive).Free;
    except
      Result := True;
    end;
  end;
end;

function IsAppOpen: Boolean;
begin
  Result := IsInUse(ExpandConstant('{app}\{#Exe}')) or IsInUse(ExpandConstant('{app}\{#Name}.Elevation.exe')) or IsInUse(ExpandConstant('{app}\{#Name}.Look.exe'))
    or IsInUse(ExpandConstant('{app}\{#Name}.Look.x64.exe'));
end;

{ Waits for it to end, and then asks for that. }
function IsAppClosed(Seconds: Integer): Boolean;
var
  Tries: Integer;
begin
  Tries := 0;
  while IsAppOpen and (Tries < Seconds * 5) do
  begin
    Sleep(200);
    Tries := Tries + 1;
  end;

  Result := not IsAppOpen;
  while not Result and (SuppressibleMsgBox(FmtMessage(CustomMessage('StillOpen'), ['{#Name}']), mbError, MB_RETRYCANCEL, IDCANCEL) = IDRETRY) do
    Result := not IsAppOpen;
end;

{ Whoever goes on while the app is open, and gives up at the first file that is in use, would be left with a part of it. Inno Setup also asks this before
  it installs, to find out which files are in use. An Abort in here it takes for an error of its own. }
function CanReplace: Boolean;
begin
  if (WizardForm.CurPageID = wpInstalling) and not IsGivenUp and not IsAppClosed(SecondsToReplace) then
  begin
    IsGivenUp := True;
    WizardForm.Close;
  end;
  Result := not IsGivenUp;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  Confirm := not IsGivenUp;
end;

function InitializeUninstall: Boolean;
begin
  { The app has ended the icon of its user, but it has no rights over those of others. }
  RunApp('--end-icon');

  { The app that started this is about to end. }
  Result := IsAppClosed(SecondsToEnd);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    { Started on its own it does what it can: it takes the package and the icon from the account it runs as. }
    if not IsStartedByApp then
      RunApp('--remove-package');

    { Whoever else is signed in may have the icon too. It must not be started once the app is gone. }
    RunApp('--remove-entries');
  end;
end;
