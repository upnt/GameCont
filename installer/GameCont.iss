; build.ps1 から AppVersion / NumericVersion / SourceDir / Agreement を渡して使う
[Setup]
; AppId は更新とアンインストールの目印。変えると別のアプリとして扱われるので変更しない
AppId={{7E0B3C52-5B0B-4C0E-9D53-6A1F0E8C2D47}
AppName=GameCont
AppVersion={#AppVersion}
AppPublisher=upnt
AppCopyright=Copyright (c) 2026 upnt
LicenseFile={#Agreement}
VersionInfoVersion={#NumericVersion}
; 管理者権限なしで、%LocalAppData%\Programs\GameCont に入れる
PrivilegesRequired=lowest
DefaultDirName={autopf}\GameCont
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
SetupIconFile=..\assets\icon.ico
UninstallDisplayIcon={app}\GameCont.exe
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

[Languages]
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

; ライブラリ（%AppData%\GameCont）には触れない。アンインストールしても残る
[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\GameCont"; Filename: "{app}\GameCont.exe"
Name: "{autodesktop}\GameCont"; Filename: "{app}\GameCont.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\GameCont.exe"; Description: "{cm:LaunchProgram,GameCont}"; Flags: nowait postinstall skipifsilent
