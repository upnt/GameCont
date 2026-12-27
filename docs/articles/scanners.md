# Scanners（ゲーム検出）

ストアごとにインストール済みのゲームを見つけるクラスです。どれも[プラグイン](plugins.md)で、ソースコードはそれぞれのリポジトリ（`GameCont-plugin-<ID>`）にあります。どのスキャナーも、ストアのアカウントやネットワークには接続せず、**PC 上に残っているインストール情報だけ**を読みます。

## 共通インターフェイス

```csharp
public interface IGameScanner
{
    string Platform { get; }
    string? Color => null;
    IReadOnlyList<Game> Scan();
}
```

- `Platform` はプラットフォーム名です。見つけたゲームの `Platform` にも同じ値を入れます。スキャン結果の統合で「どのプラットフォームのスキャンが成功したか」を判定するのに使います。
- `Color` はプラットフォームの色（`#66C0F4` の形）です。省略すると自動で決まります。
- `Scan()` はバックグラウンドスレッドから呼ばれます。画面の部品には触れないでください。
- ストアがインストールされていない場合は、例外ではなく空のリストを返します。
- 個々のゲームの情報が壊れている場合は、そのゲームだけを飛ばします。

## プラットフォームごとの検出方法

### Steam（`SteamScanner`）

```mermaid
flowchart LR
    A["レジストリ<br/>HKCU\Software\Valve\Steam<br/>SteamPath"] --> B["steamapps\libraryfolders.vdf<br/>ライブラリフォルダーの一覧"]
    B --> C["各ライブラリの<br/>steamapps\appmanifest_*.acf"]
    C --> D["appid / name / installdir"]
```

| 項目 | 内容 |
| --- | --- |
| Steam の場所 | `HKCU\Software\Valve\Steam` の `SteamPath`。無ければ `HKLM\SOFTWARE\WOW6432Node\Valve\Steam` の `InstallPath` |
| ライブラリ | Steam フォルダー自身と、`libraryfolders.vdf` の `"path"` すべて |
| ゲーム情報 | `appmanifest_*.acf` の `appid`、`name`、`installdir` |
| 除外 | `appid` が数字だけでないもの（不正なマニフェスト）、ゲームではないアプリ（appid `228980`、`1070560`、`1391110`、`1628350`）、名前が `Proton`、`Steam Linux Runtime`、`Steamworks`、`SteamVR` で始まるもの |
| 起動 | `steam://rungameid/<appid>` |
| カバー画像 | 次の順に探す：`appcache\librarycache\<appid>_header.jpg` → `appcache\librarycache\<appid>\` 以下の `header*.jpg`、`library_header*.jpg`、`library_hero*.jpg`、縦長の画像（`_japanese` のような言語付きの名前も含む） → Steam の CDN（`https://cdn.cloudflare.steamstatic.com/steam/apps/<appid>/header.jpg`） |

VDF/ACF は Valve 独自の `"キー" "値"` 形式のテキストです。`ScannerUtil` の正規表現で、キーと値の組を取り出しています。

### Epic Games（`EpicScanner`）

| 項目 | 内容 |
| --- | --- |
| 情報源 | `HKLM\SOFTWARE\WOW6432Node\Epic Games\EpicGamesLauncher` の `AppDataPath` 配下の `Manifests\*.item`（JSON）。無ければ `%ProgramData%\Epic\EpicGamesLauncher\Data\Manifests` |
| ゲーム情報 | `AppName`、`DisplayName`、`InstallLocation`、`LaunchExecutable`、`CatalogNamespace`、`CatalogItemId` |
| 除外 | DLC（`MainGameAppName` が `AppName` と違う）、インストール途中（`bIsIncompleteInstall`）、`AppCategories` に `games` を含まないもの |
| 起動 | `com.epicgames.launcher://apps/<CatalogNamespace>%3A<CatalogItemId>%3A<AppName>?action=launch&silent=true`（各値は URI 用にエスケープする） |
| アイコン | `InstallLocation` + `LaunchExecutable` の実行ファイル |
| カバー画像 | 同じデータフォルダーの `Catalog\catcache.bin`（Base64 の JSON）から、`CatalogItemId` が同じアイテムの `keyImages` の URL を使う。横長の `DieselGameBox` を優先し、縮小版を取得する |

### GOG（`GogScanner`）

| 項目 | 内容 |
| --- | --- |
| 情報源 | `HKLM\SOFTWARE\GOG.com\Games\*`（32 ビットビュー） |
| ゲーム情報 | `gameName`、`exe`、`path`、`launchParam`、`workingDir`、`gameID` |
| 除外 | `dependsOn` に値がある（DLC） |
| 起動 | 実行ファイルを直接起動（引数と作業フォルダーも指定） |

### Ubisoft Connect（`UbisoftScanner`）

| 項目 | 内容 |
| --- | --- |
| 情報源 | `HKLM\SOFTWARE\Ubisoft\Launcher\Installs\<ID>` の `InstallDir`（32 ビットビュー）。`<ID>` が数字だけでないものは無視する |
| ゲーム名 | インストールフォルダーの名前（レジストリにゲーム名が無いため） |
| 起動 | `uplay://launch/<ID>/0` |
| アイコン | インストールフォルダーから推測した実行ファイル（下の「実行ファイルの推測」参照） |

### Battle.net（`BattleNetScanner`）

| 項目 | 内容 |
| --- | --- |
| 情報源 | アンインストール情報 `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*`（32 ビットと 64 ビットの両方） |
| 対象 | `Publisher` が `Blizzard Entertainment` で、`DisplayName` が `Battle.net` ではないもの |
| 実行ファイル | `DisplayIcon` に書かれたファイル。無い場合は検出しない（推測した実行ファイルは起動しない） |
| 起動 | 実行ファイルを直接起動 |

## ScannerUtil（共通の補助処理）

| メソッド | 内容 |
| --- | --- |
| `ReadVdfPairs(text)` | VDF/ACF から `"キー" "値"` の組を辞書にする。同じキーが複数あるときは最初の値を使う |
| `ReadVdfValues(text, key)` | 指定したキーの値をすべて返す（`libraryfolders.vdf` の `path` 用） |
| `ParseIconPath(value)` | `"C:\foo\bar.exe",0` のようなアイコン指定から、引用符とアイコン番号を除いたパスを返す |
| `GuessMainExecutable(dir)` | 実行ファイルを推測する（下記） |

### 実行ファイルの推測

インストールフォルダーの直下と 1 階層下にある `.exe` のうち、名前に `unins`、`crash`、`setup`、`redist`、`vcredist`、`dxsetup`、`report`、`helper`、`install` を含まないものから、**ファイルサイズが最も大きいもの**を選びます。ゲーム本体はたいてい一番大きな実行ファイルだからです。

> [!IMPORTANT]
> 推測は外れることがあるため、結果は**アイコンの表示にだけ**使います。推測した実行ファイルを起動対象（`ExecutablePath`）にしてはいけません。意図しないプログラムを実行するおそれがあります。
