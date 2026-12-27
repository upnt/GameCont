# 6. 拡張方法

ストアへの対応、一覧の見せ方（ビュー）、検索や絞り込み、ゲームの情報の取得は、プラグインで追加できます。GameCont 本体を変える必要はありません。

## プラグインのしくみ

プラグインは、`plugin.json` と DLL を直下に入れた zip です。DLL は `GameCont.PluginApi` を参照し、次のインターフェイスのどれかを実装した**公開クラス**（引数の無いコンストラクターを持つもの）を含みます。アプリがクラスを探して作るので、登録は要りません。1 つのプラグインに複数入れてもかまいません。

| インターフェイス | できること | 例 |
| --- | --- | --- |
| `IGameScanner` | インストール済みのゲームを見つける | [Steam](https://github.com/upnt/GameCont-plugin-steam) |
| `IGameView` | 一覧の見せ方を追加する | [カード](https://github.com/upnt/GameCont-plugin-view-cards)、[タイル](https://github.com/upnt/GameCont-plugin-view-tiles)、[リスト](https://github.com/upnt/GameCont-plugin-view-list) |
| `IGameFilter` | 画面に部品を足して、表示するゲームを絞り込む | [検索](https://github.com/upnt/GameCont-plugin-search)、[絞り込み](https://github.com/upnt/GameCont-plugin-tag-filter)、[フィルターセット](https://github.com/upnt/GameCont-plugin-filter-sets) |
| `IMetadataProvider` | タグや画像を取得する（有効になるのは 1 つだけ） | [IGDB](https://github.com/upnt/GameCont-plugin-igdb) |
| `IPluginSettings` | 「プラグイン」の画面に「設定...」を出す（上のどれかと一緒に実装する） | [IGDB](https://github.com/upnt/GameCont-plugin-igdb) |

### plugin.json

```json
{
  "id": "example-store",
  "name": "Example Store",
  "version": "1.0.0",
  "category": "store",
  "description": "Example Store のゲームを見つけます。",
  "author": "your-github-name",
  "apiVersion": 1,
  "assembly": "GameCont.Plugin.ExampleStore.dll"
}
```

| 項目 | 内容 |
| --- | --- |
| `id` | 一意な ID。英小文字、数字、`-` だけ。フォルダー名と設定のキーになるので、公開したら変えない |
| `version` | `1.2.3` の形。上げると「更新」が出る |
| `author` | GitHub のユーザー名（配布元の一覧に載せるときは、リポジトリの所有者と同じにする） |
| `category` | `store`、`view`、`filter`、`metadata`。画面での見出しに使う |
| `apiVersion` | ビルドに使った `PluginApiInfo.Version`。`IGameFilter` を使うには 2 以上 |

## プラグインを作る

プラグインは、1 つずつ別のリポジトリで作ります。[ひな形](https://github.com/upnt/GameCont-plugin-template)の「Use this template」から始めるのが簡単です。

プロジェクトは `net10.0-windows` のクラスライブラリで、NuGet パッケージの `GameCont.PluginApi` を参照します。nuget.org には公開していないので、ひな形の `lib/` と `nuget.config` を使います。`.csproj` の隣に `plugin.json` を置くと、次のコマンドで zip ができます。

```powershell
dotnet build src -c Release -t:PackPlugin   # artifacts/ に zip を作る
```

### 試す

普段のライブラリに触れないよう、データの場所を変えて GameCont を起動し、「プラグイン」→「ファイルから追加...」で zip を選びます。

```powershell
$env:GAMECONT_DATA_DIR = "$PWD\artifacts\data"
& "$env:LOCALAPPDATA\Programs\GameCont\GameCont.exe"
```

### 配布する

1. `plugin.json` の `version` と同じ番号のタグ（`v1.0.0`）を push します。ひな形の設定で、GitHub Actions が zip を作り、証明書を付けて Release に載せます。
2. [GameCont-plugins](https://github.com/upnt/GameCont-plugins) に、その版を登録する PR を出します。確認が済むと、アプリの一覧に載ります。更新するときも同じです。
## 例：ストアに対応する

```csharp
using GameCont.Models;
using GameCont.Plugins;
using Microsoft.Win32;

namespace GameCont.Plugin.ExampleStore;

public class ExampleStoreScanner : IGameScanner
{
    public string Platform => "Example Store";
    public string? Color => "#FF6B9D";   // 省略すると、名前から自動で決まる

    public IReadOnlyList<Game> Scan()
    {
        var result = new List<Game>();
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var games = hklm.OpenSubKey(@"SOFTWARE\ExampleStore\Games");
        if (games == null) return result;   // ストアが入っていない → 空のリスト

        foreach (var id in games.GetSubKeyNames())
        {
            using var key = games.OpenSubKey(id);
            var name = key?.GetValue("Name") as string;
            var dir = key?.GetValue("InstallDir") as string;
            if (name == null || dir == null) continue;   // 壊れた情報 → そのゲームだけ飛ばす

            result.Add(new Game
            {
                Id = "examplestore:" + id,                // 毎回同じになる値を使う
                Platform = Platform,
                Name = name,
                InstallPath = dir,
                LaunchUri = $"examplestore://launch/{Uri.EscapeDataString(id)}",
                IconPath = ScannerUtil.GuessMainExecutable(dir),
            });
        }
        return result;
    }
}
```

| 決まり | 理由 |
| --- | --- |
| `Id` は「接頭辞:ストア内の ID」にし、同じゲームなら毎回同じ値にする | 再スキャンで同じゲームと判定できないと、お気に入りやプレイ記録が消える |
| ストアが入っていないときは空のリストを返す | 例外を出すと、エラーとして表示されてしまう |
| ゲーム一覧そのものが読めないときは例外を出す | 例外を出すと「スキャン失敗」として扱われ、そのストアのゲームが削除されずに残る。空のリストを返すと、全部アンインストールされたと判断される |
| 1 本のゲームの情報が壊れているときは、そのゲームだけ飛ばす | ほかのゲームまで見つからなくなるのを防ぐ |
| `LaunchUri` か `ExecutablePath` の少なくとも一方を入れる | どちらも無いと起動できない |
| URI に入れる値は検証するかエスケープし、推測した実行ファイルは起動に使わない | 意図しないプログラムを実行しないため（[セキュリティ上の配慮](architecture.md#セキュリティ上の配慮)） |
| 画面の部品に触れない | `Scan()` はバックグラウンドスレッドで実行される |

## 例：ビューを作る

```csharp
using System.Windows;
using System.Windows.Controls;
using GameCont.Models;
using GameCont.Plugins;

namespace GameCont.Plugin.NamesView;

public class NamesView : IGameView
{
    public string Id => "names";
    public string Name => "名前だけ";
    public string Glyph => "≡";

    public FrameworkElement Create(IGameViewHost host) =>
        new ListBox { ItemsSource = host.Games, DisplayMemberPath = nameof(Game.DisplayName) };
}
```

- 検索と絞り込みは `host.Games` に反映済みです。並べ替えは `host.Games.SortDescriptions` で変えられます。
- ゲームを表す部品の `DataContext` を `Game` にしておくと（`ListBox` などの `ItemsSource` に渡せばそうなります）、ダブルクリックでの起動と右クリックのメニューが動きます。
- 起動とお気に入りのボタンを置くときは、`host.LaunchCommand` と `host.ToggleFavoriteCommand` に `Game` を渡します。
- 大きさなどの設定は `host.SetSetting` で保存し、`Create` の中で `host.GetSetting` で読みます。
- 見た目をそろえるには、[テーマ](ui.md#テーマ)の `CardBrush` などを `{StaticResource}` で使います。カバー画像は `CoverConverter` で読み込みます。

## 例：絞り込みを作る

```csharp
using System.Windows;
using System.Windows.Controls;
using GameCont.Models;
using GameCont.Plugins;

namespace GameCont.Plugin.FavoritesOnly;

public class FavoritesOnly : IGameFilter
{
    public FilterPlacement Placement => FilterPlacement.Bar;   // ほかに Sidebar と Header
    public IGameFilterControl Create(IGameFilterHost host) => new Control(host);

    sealed class Control : CheckBox, IGameFilterControl
    {
        public Control(IGameFilterHost host)
        {
            Content = "お気に入りだけ";
            Click += (_, _) => host.Refresh();   // 条件が変わったら知らせる
        }

        public FrameworkElement View => this;
        public bool Matches(Game game) => IsChecked != true || game.IsFavorite;
    }
}
```

- 一覧に出るのは、入っているすべての部品の `Matches` を満たすゲームです。ほかの部品が無くても動くように作ります。
- 非表示のゲームは、どれかの部品が `ShowsHidden` で true を返すときだけ対象になります。
- 「選ぶと何本残るか」は、`host.GetCandidates` で数えます。
- 条件に名前を付けて保存できるものは `SaveCommands` を実装します。`host.SaveCommands` を使う部品（絞り込みなど）に、保存のボタンが出ます。
- 条件にタグを保存するときは、`SavedTags` で使っているタグを返し、`OnLibraryChanged` で `TagRules.Current.Resolve` を通して、名前の変更に合わせます。
- 例外を出した部品は、アプリを起動し直すまで外されます。
- タグを選ぶパネルは `TagPicker`、データの保存は `DataFile` を使えます。

## 色を変える

色は `App.xaml` の `SolidColorBrush` リソースにまとめています（[UI のテーマ](ui.md#テーマ)）。ここを変えると、アプリ全体の色が変わります。プラットフォームの色は、プラグインの `IGameScanner.Color` か `PlatformInfo.Colors` で変えられます。

## このドキュメントを更新する

```powershell
# 初回のみ：DocFX（ローカルツール）を復元
dotnet tool restore

# DocFX は参照しているプロジェクトをビルドしないので、先にビルドする
dotnet build PluginApi -c Release

# ドキュメントサイトを生成して、ブラウザで確認（http://localhost:8080）
dotnet docfx docs/docfx.json --serve
```

- 記事は `docs/articles/*.md` です。新しいページを作ったら `docs/articles/toc.yml` に追加します。
- API リファレンス（`docs/api/`）は、ソースコードの `///` コメントから自動で作られます。直接編集しないでください。
- 生成されたサイトは `docs/_site/` に出力されます。
- `main` に入ると、GitHub Actions が [GitHub Pages](https://upnt.github.io/GameCont/) に反映します。PR ではビルドだけを行い、リンク切れなどの警告があれば失敗させます。
