; build.ps1 から AppVersion / NumericVersion / SourceDir / PluginsDir / Agreement を渡して使う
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

[CustomMessages]
ja.TypeStandard=標準（Steam、Epic Games、IGDB、カード）
en.TypeStandard=Standard (Steam, Epic Games, IGDB, and Cards)
ja.TypeNone=プラグインなし（ビューを追加するまで、一覧は表示されません）
en.TypeNone=No plugins (games are not shown until you add a view)
ja.TypeCustom=選んで入れる
en.TypeCustom=Choose plugins
ja.PluginCards=ビュー: カード（大きな画像）
en.PluginCards=View: Cards (large images)
ja.PluginTiles=ビュー: タイル（一度にたくさん表示）
en.PluginTiles=View: Tiles (many games at once)
ja.PluginList=ビュー: リスト（列で並べ替え）
en.PluginList=View: List (sortable columns)
ja.PluginSearch=検索（名前で探す）
en.PluginSearch=Search (by name)
ja.PluginTagFilter=絞り込み（タグで選ぶ）
en.PluginTagFilter=Filter (by tags)
ja.PluginFilterSets=フィルターセット（条件を保存して階層で整理）
en.PluginFilterSets=Filter sets (save conditions as a tree)
ja.PluginIgdb=IGDB（タグと画像の自動取得。あとで設定が必要）
en.PluginIgdb=IGDB (tags and images; needs setup later)

[Messages]
ja.WizardSelectComponents=プラグインの選択
ja.SelectComponentsDesc=最初に入れるプラグインを選びます。
ja.SelectComponentsLabel2=あとからアプリの「プラグイン」で追加や削除ができます。準備ができたら「次へ」をクリックしてください。
en.WizardSelectComponents=Select Plugins
en.SelectComponentsDesc=Which plugins should be installed?
en.SelectComponentsLabel2=You can add or remove plugins later in the app. Click Next when you are ready to continue.

[Types]
Name: "standard"; Description: "{cm:TypeStandard}"
Name: "none"; Description: "{cm:TypeNone}"
Name: "custom"; Description: "{cm:TypeCustom}"; Flags: iscustom

[Components]
Name: "steam"; Description: "Steam"; Types: standard
Name: "epic"; Description: "Epic Games"; Types: standard
Name: "gog"; Description: "GOG"
Name: "ubisoft"; Description: "Ubisoft Connect"
Name: "battlenet"; Description: "Battle.net"
Name: "igdb"; Description: "{cm:PluginIgdb}"; Types: standard
Name: "cards"; Description: "{cm:PluginCards}"; Types: standard
Name: "tiles"; Description: "{cm:PluginTiles}"
Name: "list"; Description: "{cm:PluginList}"
Name: "search"; Description: "{cm:PluginSearch}"
Name: "tagfilter"; Description: "{cm:PluginTagFilter}"
Name: "filtersets"; Description: "{cm:PluginFilterSets}"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

; ライブラリ（%AppData%\GameCont）には触れない。アンインストールしても残る
[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; プラグインはアプリが管理するデータなので、最初の 1 回だけ置き、アンインストールでも消さない
#define PluginFlags "ignoreversion uninsneveruninstall"
#define PluginRoot "{userappdata}\GameCont\plugins"
Source: "{#PluginsDir}\steam\*"; DestDir: "{#PluginRoot}\steam"; Components: steam; Check: IsFirstPluginSetup; Flags: {#PluginFlags}
Source: "{#PluginsDir}\epic\*"; DestDir: "{#PluginRoot}\epic"; Components: epic; Check: IsFirstPluginSetup; Flags: {#PluginFlags}
Source: "{#PluginsDir}\gog\*"; DestDir: "{#PluginRoot}\gog"; Components: gog; Check: IsFirstPluginSetup; Flags: {#PluginFlags}
Source: "{#PluginsDir}\ubisoft\*"; DestDir: "{#PluginRoot}\ubisoft"; Components: ubisoft; Check: IsFirstPluginSetup; Flags: {#PluginFlags}
Source: "{#PluginsDir}\battlenet\*"; DestDir: "{#PluginRoot}\battlenet"; Components: battlenet; Check: IsFirstPluginSetup; Flags: {#PluginFlags}
Source: "{#PluginsDir}\igdb\*"; DestDir: "{#PluginRoot}\igdb"; Components: igdb; Check: IsFirstPluginSetup; Flags: {#PluginFlags}
Source: "{#PluginsDir}\view-tiles\*"; DestDir: "{#PluginRoot}\view-tiles"; Components: tiles; Check: IsFirstPluginSetup; Flags: {#PluginFlags}
Source: "{#PluginsDir}\view-list\*"; DestDir: "{#PluginRoot}\view-list"; Components: list; Check: IsFirstPluginSetup; Flags: {#PluginFlags}
Source: "{#PluginsDir}\view-cards\*"; DestDir: "{#PluginRoot}\view-cards"; Components: cards; Check: IsFirstPluginSetup; Flags: {#PluginFlags}
Source: "{#PluginsDir}\search\*"; DestDir: "{#PluginRoot}\search"; Components: search; Check: IsFirstPluginSetup; Flags: {#PluginFlags}
Source: "{#PluginsDir}\tag-filter\*"; DestDir: "{#PluginRoot}\tag-filter"; Components: tagfilter; Check: IsFirstPluginSetup; Flags: {#PluginFlags}
Source: "{#PluginsDir}\filter-sets\*"; DestDir: "{#PluginRoot}\filter-sets"; Components: filtersets; Check: IsFirstPluginSetup; Flags: {#PluginFlags}

[Icons]
Name: "{autoprograms}\GameCont"; Filename: "{app}\GameCont.exe"
Name: "{autodesktop}\GameCont"; Filename: "{app}\GameCont.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\GameCont.exe"; Description: "{cm:LaunchProgram,GameCont}"; Flags: nowait postinstall skipifsilent

[Code]
var
  FirstPluginSetup: Boolean;

// プラグインのフォルダーがすでにあれば、アプリで追加や削除をした結果なので触らない（消したものを戻さず、新しい版を古い版で上書きしない）
function InitializeSetup: Boolean;
begin
  FirstPluginSetup := not DirExists(ExpandConstant('{#PluginRoot}'));
  Result := True;
end;

function IsFirstPluginSetup: Boolean;
begin
  Result := FirstPluginSetup;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = wpSelectComponents) and not FirstPluginSetup;
end;

// プラグインに触らないときは、確認画面にも出さない
function UpdateReadyMemo(Space, NewLine, MemoUserInfo, MemoDir, MemoType, MemoComponents, MemoGroup, MemoTasks: String): String;
begin
  Result := MemoDir;
  if FirstPluginSetup then
    Result := Result + NewLine + NewLine + MemoType + NewLine + NewLine + MemoComponents;
  if MemoTasks <> '' then
    Result := Result + NewLine + NewLine + MemoTasks;
end;
