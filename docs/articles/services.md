# Services（処理）

`Services/` には、ライブラリの管理、保存、ゲームの起動、プラグインの管理など、画面に依存しない処理があります。プラグインからも使う `AppPaths`、`DataFile`、`IconHelper`、`WindowTheme` は `PluginApi/Services/` にあります。

## LibraryService

ライブラリ全体を管理するクラスです（`Services/LibraryService.cs`）。`MainWindow` が 1 つだけ持ちます。

| メンバー | 内容 |
| --- | --- |
| `Games` | ライブラリの全ゲーム（`ObservableCollection<Game>`）。画面はこれを表示する |
| `SavedTags` | プラグインが保存している条件の、使っているタグ。タグ管理とタグの候補に出す |
| `Rules` | タグの名前変更・統合・削除のルール |
| `AllTags()` | ライブラリ内のすべてのタグ |
| `Load()` | 保存ファイルからライブラリとタグのルールを読み込む |
| `Save()` / `SaveRules()` | ライブラリ / タグのルールを保存する |
| `Add(game)` / `Remove(game)` | ゲームを追加・削除して保存する |
| `IsScanned(game)` | 見つけたプラグインが今もあり、削除しても次のスキャンで戻ってくるゲームか |
| `ScanAsync()` | ストアのプラグイン（`IGameScanner`）をすべて実行し、結果をライブラリに統合して保存する |

### スキャン結果の統合ルール

`ScanAsync` は次の手順で動きます。`Games` を変更するため、UI スレッドから呼び出す必要があります。

1. 全スキャナーをバックグラウンドスレッドで順に実行します。例外を出したスキャナーはエラーとして記録し、そのプラットフォームを「スキャン失敗」として扱います。
2. 見つかったゲームを `Id` で既存のライブラリと照合します。
   - **すでにある**：`UpdateFrom` でインストール情報だけを更新します。ユーザーデータは残ります。
   - **新しい**：ライブラリに追加します。
3. 次の条件をすべて満たすゲームを、アンインストールされたものとして削除します。
   - 手動追加ではない
   - そのプラットフォームのスキャンが成功した
   - 今回のスキャンで見つからなかった
4. 保存して、結果（`ScanResult`：検出数、新規数、削除数、エラー一覧）を返します。

プラグインが無いストアは「成功した」に入らないので、プラグインを削除してもゲームは残ります。「スキャンが成功した」を条件にしているのは、ランチャーの設定が一時的に読めなかっただけで、そのストアのゲームがすべて消えてしまうのを防ぐためです。

## LibraryStore と DataFile

`LibraryStore` は、ライブラリ、タグのルール、画面の設定を JSON ファイルに保存・読み込みする静的クラスです（`Services/LibraryStore.cs`）。読み書きそのものは、プラグインも使う `DataFile`（`PluginApi/Services/DataFile.cs`）が行います。

- 保存先は `%AppData%\GameCont` の `library.json`、`tags.json`、`settings.json` です。`filters.json` は、フィルターセットのプラグインが `DataFile` で読み書きします。
- 日本語がそのまま読めるように、`JavaScriptEncoder.UnsafeRelaxedJsonEscaping` を使って `\uXXXX` 形式に変換しないようにしています。
- 保存中にアプリが落ちてもファイルが壊れないよう、一度 `.tmp` に書いてから置き換えます。
- 読み込みに失敗したときは、元のファイルを `.broken` にコピーしてから空の状態で起動します。次の保存で元のデータが上書きされても、`.broken` から復旧できます。

ファイルの中身は [データ保存形式](data.md) を参照してください。

## TagService

タグ管理画面から使う、ライブラリ全体のタグ操作です（`Services/TagService.cs`）。名前の変更はルールとして記録するので、IGDB から取り直したタグにも効きます。足したタグも同時に書き換えます。フィルターセットの条件は、プラグインがこのルールに合わせて書き換えます。そのため、プラグインを外している間に変えた名前も、入れ直したときに反映されます。

## プラグインの管理

`Services/Plugins/` にあります。

| クラス | 役割 |
| --- | --- |
| `PluginManifest` | プラグインの説明書（`plugin.json`）と、その検査 |
| `PluginManager` | 読み込み、インストール、削除。`Scanners`、`Views`、`Filters`、`Metadata` で機能を提供する |
| `PluginLoadContext` | プラグイン 1 つ分の DLL の読み込み先 |
| `PluginCatalog` | 配布元の一覧の取得と、zip のダウンロードと SHA-256 の確認 |

- DLL はメモリに読んでから使うので、動いている間でもファイルを消せます。
- 一度読み込んだ DLL は入れ替えられないため、更新は起動し直すと反映されます。追加と削除はすぐに反映されます。
- インストールは、別のフォルダーに展開して確かめてから置き換えます。途中で失敗しても、今のプラグインは残ります。
- 読み込めないプラグインがあっても、ほかのプラグインとアプリは動きます。理由は「プラグイン」の画面に出ます。

## IGDB

IGDB との通信は [IGDB プラグイン](https://github.com/upnt/GameCont-plugin-igdb)にあります。

| クラス | 役割 |
| --- | --- |
| `IgdbPlugin` | プラグインの入口（`IMetadataProvider`、`IPluginSettings`） |
| `IgdbClient` | API の呼び出し。1 秒あたり 4 回までに抑え、トークンはアプリ全体で共有する |
| `IgdbTagService` | ゲームの照合と、タグへの変換。`MatcherVersion` を上げると、古い版で照合したゲームを次回に処理し直す |
| `IgdbTranslations` | IGDB の英語名を日本語にする翻訳表 |
| `IgdbCredentialStore` | クライアント ID とシークレットを DPAPI で暗号化して `igdb.dat` に保存する |

## GameLauncher

ゲームを起動する静的クラスです（`Services/GameLauncher.cs`）。

起動方法は次の優先順位で決まります。

1. **`LaunchUri` がある**：URI を開きます。`shell:` で始まる URI（Xbox / Microsoft Store アプリ用）は `explorer.exe` に渡して開きます。それ以外（`steam://` など）は Windows に関連付けられたアプリで開きます。
2. **`ExecutablePath` がある**：ファイルが存在するか確認してから起動します。作業フォルダーは `WorkingDirectory` が存在すればそれを、なければ実行ファイルのあるフォルダーを使います。
3. **どちらもない**：例外を投げます（画面にはエラーメッセージを表示します）。

戻り値は、実行ファイルを直接起動したときだけ `Process` です。URI で起動した場合はランチャーがゲームを起動するので、GameCont からはゲームのプロセスがわからず `null` を返します。この戻り値をプレイ時間の計測に使います（[主要な処理の流れ](flows.md) 参照）。

## IconHelper

実行ファイルからアイコンを取り出す静的クラスです（`PluginApi/Services/IconHelper.cs`）。

1. `PrivateExtractIcons`（user32.dll）で 128×128 ピクセルのアイコンを取り出します。
2. 取り出せなかったとき（`.lnk` などアイコンを持たないファイル）は、`SHGetFileInfo`（shell32.dll）でシェルが表示するアイコンを取得します。
3. アイコンハンドルを WPF の画像に変換し、`Freeze` してからハンドルを破棄します。

結果（失敗も含む）はパスごとにキャッシュするので、同じファイルを何度も読みません。

## WindowTheme

ウィンドウのタイトルバーをダークモードにする補助クラスです（`PluginApi/Services/WindowTheme.cs`）。`DwmSetWindowAttribute` に `DWMWA_USE_IMMERSIVE_DARK_MODE`（20）を指定します。

## CoverConverter

カバー画像の URL またはファイルパスを WPF の画像に変換するコンバーターです（`PluginApi/CoverConverter.cs`）。ビューのプラグインが使います。

- 読み込めるのは **`https://` の URL と、この PC 上の画像ファイルだけ**です（`TryGetAllowedUri`）。`http://` は通信を盗み見・改ざんされるおそれがあるため、ネットワーク上の共有フォルダー（`\\サーバー\共有\…`）は接続時に Windows の認証情報が送られるおそれがあるため、読み込みません。
- 画像は幅 464 ピクセルに縮小して読み込み、メモリ使用量を抑えます。
- 読み込んだ画像はパスごとにキャッシュします。絞り込みを変えてカードが作り直されても、画像を再ダウンロードしません。
- ファイルが無い場合や URL が不正な場合は `null` を返します。カードには代わりにアイコンか頭文字が表示されます。
