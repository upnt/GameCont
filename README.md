# GameCont

この PC のゲームを、ひとつのライブラリで管理・起動する Windows アプリです。**Steam / Epic Games / GOG / Ubisoft Connect / Battle.net** などへの対応は、プラグインで追加します。

![GameCont の画面（サンプルのゲーム）](docs/images/screenshot.png)

- [ダウンロード](https://github.com/upnt/GameCont/releases/latest)
- [ドキュメント](https://upnt.github.io/GameCont/)

> [!NOTE]
> 個人が開発しているアプリです。Valve、Epic Games、GOG、Ubisoft、Blizzard Entertainment、Twitch（IGDB）、Microsoft とは関係がなく、各社の承認や後援を受けたものではありません。

## プラグイン

本体が持つのは、手動での追加、タグ、起動だけです。一覧の表示や検索も含めて、ほかの機能はプラグインです。インストールのときに「標準」（Steam、Epic Games、IGDB、カード）、「プラグインなし」、個別の選択から選べます。あとから左下の「プラグイン」で、インターネット経由の追加もできます（[使い方](docs/articles/plugins.md)）。

| 種類 | プラグイン |
| --- | --- |
| 対応アプリ | Steam、Epic Games、GOG、Ubisoft Connect、Battle.net |
| ビュー（一覧の見せ方） | カード（大きな画像）、タイル（一度にたくさん表示）、リスト（列で並べ替え） |
| 検索と絞り込み | 検索（名前）、絞り込み（タグ）、フィルターセット（条件を保存して階層で整理） |
| ゲームの情報 | IGDB（タグと画像の自動取得） |

## 対応アプリ

| アプリ | 検出元 | 起動方法 |
| --- | --- | --- |
| Steam | `libraryfolders.vdf` / `appmanifest_*.acf` | `steam://rungameid/<id>` |
| Epic Games | `EpicGamesLauncher\Data\Manifests\*.item` | `com.epicgames.launcher://apps/...` |
| GOG（動作未確認） | レジストリ `GOG.com\Games` | exe を直接起動 |
| Ubisoft Connect（動作未確認） | レジストリ `Ubisoft\Launcher\Installs` | `uplay://launch/<id>/0` |
| Battle.net（動作未確認） | アンインストール情報（Publisher = Blizzard） | exe を直接起動 |

読み込むのは、PC に残っているインストール情報だけです。各アプリのアカウントには接続しません。これ以外のゲーム（Xbox / Microsoft Store、EA app、エミュレーターなど）は手動で追加できます。詳しくは[対応アプリと読み取る情報](docs/articles/supported-apps.md)を参照してください。

## 機能

- インストール済みゲームの自動検出（プラグイン）と、実行ファイル・ショートカット・起動 URI の手動追加（ドラッグ＆ドロップ対応）
- お気に入り、非表示、タグ
- 検索とタグでの絞り込み（プラグイン）。[IGDB](https://www.igdb.com/) のプラグインを設定すると、ジャンルやプレイ人数などのタグを自動で取得
- フィルターセット（プラグイン）: 絞り込みを保存し、階層にしてツリー表示。人数別・ジャンル別のように、切り口の違うツリーを複数作れます
- カバー画像（Steam と Epic Games は自動取得、その他は IGDB の画像か exe のアイコン。任意の画像も設定可能）

| 操作 | 内容 |
| --- | --- |
| カードをダブルクリック / ホバーして「プレイ」 | ゲームを起動 |
| 右クリック | お気に入り・フォルダを開く・編集・非表示・削除 |
| Ctrl+F | 検索（検索のプラグインがあるとき） |
| F5 | 再スキャン |

ライブラリは `%AppData%\GameCont` に保存されます。

## 開発

.NET 10 SDK が必要です。

```powershell
dotnet run                            # 実行
dotnet test tests/GameCont.Tests      # テスト
dotnet tool restore
dotnet build PluginApi -c Release     # ドキュメントの準備
dotnet docfx docs/docfx.json --serve  # ドキュメント（http://localhost:8080）
```

タグを push すると、GitHub Actions がインストーラーを作ります（[リリース手順](docs/articles/releasing.md)）。プラグインは 1 つずつ別のリポジトリ（[一覧](https://github.com/upnt/GameCont-plugins)）にあります。作り方は[拡張方法](docs/articles/extending.md)を参照してください。

## ライセンス

[MIT License](LICENSE)。インストーラーには .NET ランタイムが含まれ、その一部には Microsoft のライセンスが適用されます（[一覧](installer/licenses/README.txt)）。

ゲームの情報の提供元は [IGDB.com](https://www.igdb.com/) です。アプリ名やゲーム名は各社の商標または登録商標で、ゲームの画像の権利はそれぞれの権利者にあります。
