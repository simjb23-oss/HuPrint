; 휴프린트 미니 설치 마법사 (Inno Setup 6) — ISCC setup.iss   (한국어 · English · 中文)
; 유다오 블루투스 미니 프린터 PC판. 회사 프린터용 휴프린트(HuPrinter)와 다른 프로그램이다.
#define Ver "1.0.1"

[Setup]
AppId={{5E2C7A41-8B3D-4F6A-9C1E-7D4B2A9F0C63}
AppName={cm:AppTitle}
AppVersion={#Ver}
AppVerName={cm:AppTitle} {#Ver}
AppPublisher=Hurom
VersionInfoVersion={#Ver}.0.0
VersionInfoCompany=Hurom
VersionInfoDescription=HuPrint mini Setup
DefaultDirName={localappdata}\Programs\HuPrint
DefaultGroupName={cm:AppTitle}
PrivilegesRequired=lowest
OutputDir=out
OutputBaseFilename=HuPrint_Setup
SetupIconFile=..\icon\huprint.ico
UninstallDisplayIcon={app}\HuPrint.exe
UninstallDisplayName={cm:AppTitle}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
DisableProgramGroupPage=yes
ShowLanguageDialog=auto

[Languages]
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "zh"; MessagesFile: "i18n\zh.isl"

[CustomMessages]
ko.AppTitle=휴프린트 미니
en.AppTitle=HuPrint mini
zh.AppTitle=休打印 迷你
ko.TaskDesktop=바탕화면에 바로가기 만들기
en.TaskDesktop=Create a desktop shortcut
zh.TaskDesktop=创建桌面快捷方式
ko.RunNow=휴프린트 미니 바로 실행
en.RunNow=Launch HuPrint mini now
zh.RunNow=立即运行休打印 迷你

[Tasks]
Name: "desktopicon"; Description: "{cm:TaskDesktop}"

[Files]
Source: "..\HuPrint.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{cm:AppTitle}"; Filename: "{app}\HuPrint.exe"
Name: "{userdesktop}\{cm:AppTitle}"; Filename: "{app}\HuPrint.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\HuPrint.exe"; Description: "{cm:RunNow}"; Flags: nowait postinstall skipifsilent
