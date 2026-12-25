# 6. 拡張方法

## 新しいストアに対応する

新しいストアのゲームを自動で見つけられるようにするには、スキャナーを 1 つ追加します。ここでは架空のストア「Example Store」を例に説明します。

### 手順 1：プラットフォーム名と色を登録する

`Models/PlatformInfo.cs` に定数を追加し、色と並び順にも加えます。画面と文書に書いてある対応アプリの一覧（`MainWindow`、`SettingsWindow`、`README.md`、`docs/index.md`、[対応アプリと読み取る情報](supported-apps.md)）にも足してください。

```csharp
public const string ExampleStore = "Example Store";

static readonly string[] Order = [Steam, Epic, Gog, Ubisoft, BattleNet, ExampleStore];

static readonly Dictionary<string, string> KnownColors = new(StringComparer.OrdinalIgnoreCase)
{
    // ...
    [ExampleStore] = "#FF6B9D",
};
```

色を登録しなくても動きます。その場合は、名前から自動で選ばれた色になります。

### 手順 2：スキャナーを作る

`Services/Scanners/` に `IGameScanner` を実装したクラスを追加します。

```csharp
using GameCont.Models;
using Microsoft.Win32;

namespace GameCont.Services.Scanners;

public class ExampleStoreScanner : IGameScanner
{
    public string Platform => PlatformInfo.ExampleStore;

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
                LaunchUri = $"examplestore://launch/{id}",
                IconPath = ScannerUtil.GuessMainExecutable(dir),
            });
        }
        return result;
    }
}
```

### 手順 3：スキャナーを登録する

`Services/LibraryService.cs` のスキャナー一覧に追加します。

```csharp
readonly IGameScanner[] _scanners =
[
    new SteamScanner(),
    // ...
    new ExampleStoreScanner(),
];
```

### スキャナーを作るときの決まり

| 決まり | 理由 |
| --- | --- |
| `Id` は「接頭辞:ストア内の ID」にし、同じゲームなら毎回同じ値にする | 再スキャンで同じゲームと判定できないと、お気に入りやプレイ記録が消える |
| ストアが入っていないときは空のリストを返す | 例外を出すと、エラーとして表示されてしまう |
| ゲーム一覧そのものが読めないときは例外を出す | 例外を出すと「スキャン失敗」として扱われ、そのストアのゲームが削除されずに残る。空のリストを返すと、全部アンインストールされたと判断される |
| 1 本のゲームの情報が壊れているときは、そのゲームだけ飛ばす | ほかのゲームまで見つからなくなるのを防ぐ |
| `LaunchUri` か `ExecutablePath` の少なくとも一方を入れる | どちらも無いと起動できない |
| プレイ時間を測りたいなら `ExecutablePath` を使う | URI で起動するとプロセスを追跡できない |
| 画面の部品に触れない | `Scan()` はバックグラウンドスレッドで実行される |

## 色を変える

色は `App.xaml` の `SolidColorBrush` リソースにまとめています（[UI のテーマ](ui.md#テーマ)）。ここを変えると、アプリ全体の色が変わります。プラットフォームの色は `PlatformInfo.KnownColors` で変えられます。

## このドキュメントを更新する

```powershell
# 初回のみ：DocFX（ローカルツール）を復元
dotnet tool restore

# ドキュメントサイトを生成して、ブラウザで確認（http://localhost:8080）
dotnet docfx docs/docfx.json --serve
```

- 記事は `docs/articles/*.md` です。新しいページを作ったら `docs/articles/toc.yml` に追加します。
- API リファレンス（`docs/api/`）は、ソースコードの `///` コメントから自動で作られます。直接編集しないでください。
- 生成されたサイトは `docs/_site/` に出力されます。
- `main` に入ると、GitHub Actions が [GitHub Pages](https://upnt.github.io/GameCont/) に反映します。PR ではビルドだけを行い、リンク切れなどの警告があれば失敗させます。
