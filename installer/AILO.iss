#define AppVersion "0.6.0"
#define BrowserKey "Software\Clients\StartMenuInternet\AILO"
#define Caps BrowserKey + "\Capabilities"

[Setup]
AppId={{FC4C64A7-BF5B-4883-9734-241959264733}
AppName=AILO
AppVersion={#AppVersion}
AppPublisher=Cinailo Corp
AppVerName=AILO {#AppVersion}
VersionInfoVersion={#AppVersion}.0
VersionInfoCompany=Cinailo Corp
VersionInfoDescription=Установка AILO
VersionInfoProductName=AILO
DefaultDirName={localappdata}\Programs\AILO
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=auto
ChangesAssociations=yes
SetupIconFile=..\src\ailo.ico
UninstallDisplayIcon={app}\AILO.exe
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
OutputDir=..\release
OutputBaseFilename=AILO-Setup-{#AppVersion}-x64
CloseApplications=no
AppMutex=Local\Cinailo.AILO.9d26c5f9.Running

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: desktopicon; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Ярлыки"

[Files]
Source: "..\dist\AILO.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\AILO.Update.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\AILO.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\*.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\dist\ui\*"; DestDir: "{app}\ui"; Flags: ignoreversion
Source: "..\dist\voice-ru\*"; DestDir: "{app}\voice-ru"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\dist\voice-en\*"; DestDir: "{app}\voice-en"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\.build\MicrosoftEdgeWebview2Setup.exe"; Flags: dontcopy

[Icons]
Name: "{userprograms}\AILO"; Filename: "{app}\AILO.exe"; WorkingDir: "{app}"; IconFilename: "{app}\AILO.ico"
Name: "{userdesktop}\AILO"; Filename: "{app}\AILO.exe"; WorkingDir: "{app}"; IconFilename: "{app}\AILO.ico"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "{#BrowserKey}"; ValueType: string; ValueData: "AILO"; Flags: uninsdeletekey
Root: HKCU; Subkey: "{#BrowserKey}\DefaultIcon"; ValueType: string; ValueData: "{app}\AILO.exe,0"
Root: HKCU; Subkey: "{#BrowserKey}\shell\open\command"; ValueType: string; ValueData: """{app}\AILO.exe"""
Root: HKCU; Subkey: "{#Caps}"; ValueType: string; ValueName: "ApplicationName"; ValueData: "AILO"
Root: HKCU; Subkey: "{#Caps}"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "Веб-браузер AILO от Cinailo Corp"
Root: HKCU; Subkey: "{#Caps}"; ValueType: string; ValueName: "ApplicationIcon"; ValueData: "{app}\AILO.exe,0"
Root: HKCU; Subkey: "{#Caps}\Startmenu"; ValueType: string; ValueName: "StartMenuInternet"; ValueData: "AILO"
Root: HKCU; Subkey: "{#Caps}\URLAssociations"; ValueType: string; ValueName: "http"; ValueData: "AILO.URL"
Root: HKCU; Subkey: "{#Caps}\URLAssociations"; ValueType: string; ValueName: "https"; ValueData: "AILO.URL"
Root: HKCU; Subkey: "{#Caps}\FileAssociations"; ValueType: string; ValueName: ".htm"; ValueData: "AILO.HTML"
Root: HKCU; Subkey: "{#Caps}\FileAssociations"; ValueType: string; ValueName: ".html"; ValueData: "AILO.HTML"
Root: HKCU; Subkey: "Software\Classes\AILO.URL"; ValueType: string; ValueData: "Ссылка AILO"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\AILO.URL"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\AILO.URL\DefaultIcon"; ValueType: string; ValueData: "{app}\AILO.exe,0"
Root: HKCU; Subkey: "Software\Classes\AILO.URL\shell\open\command"; ValueType: string; ValueData: """{app}\AILO.exe"" ""%1"""
Root: HKCU; Subkey: "Software\Classes\AILO.HTML"; ValueType: string; ValueData: "HTML-документ AILO"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\AILO.HTML\DefaultIcon"; ValueType: string; ValueData: "{app}\AILO.exe,0"
Root: HKCU; Subkey: "Software\Classes\AILO.HTML\shell\open\command"; ValueType: string; ValueData: """{app}\AILO.exe"" ""%1"""
Root: HKCU; Subkey: "Software\Classes\.htm\OpenWithProgids"; ValueType: string; ValueName: "AILO.HTML"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.html\OpenWithProgids"; ValueType: string; ValueName: "AILO.HTML"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "AILO"; ValueData: "{#Caps}"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\AILO.exe"; Description: "Запустить AILO"; Flags: nowait postinstall skipifsilent
Filename: "ms-settings:defaultapps?registeredAppUser=AILO"; Description: "Открыть выбор браузера по умолчанию в Windows"; Flags: shellexec nowait postinstall skipifsilent unchecked

[Code]
function HasRuntime: Boolean;
var
  Version: String;
  Key: String;
begin
  Key := 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  Result := (RegQueryStringValue(HKLM32, Key, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0')) or
            (RegQueryStringValue(HKCU, Key, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0'));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
  Release: Cardinal;
begin
  Result := '';
  if not RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) or (Release < 528040) then
  begin
    Result := 'Установите .NET Framework 4.8 через Центр обновления Windows и повторите установку.';
    Exit;
  end;
  if HasRuntime then Exit;
  ExtractTemporaryFile('MicrosoftEdgeWebview2Setup.exe');
  if not Exec(ExpandConstant('{tmp}\MicrosoftEdgeWebview2Setup.exe'), '/silent /install', '', SW_HIDE, ewWaitUntilTerminated, Code) or not HasRuntime then
    Result := 'Не удалось установить Microsoft Edge WebView2 Runtime. Проверьте подключение к интернету и повторите установку.';
end;
