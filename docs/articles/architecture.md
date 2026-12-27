# 2. 全体構成

GameCont は、本体と、あとから追加するプラグインに分かれています。どちらも共通のライブラリ `GameCont.PluginApi` を参照し、本体とプラグインが互いを直接参照することはありません。

```mermaid
flowchart TD
    subgraph UI["UI（画面）"]
        MW[MainWindow]
        FL["FilterList（絞り込みの部品）"]
        PW[PluginManagerWindow]
        EW["EditGameWindow / TagManagerWindow など"]
    end

    subgraph SV["Services（処理）"]
        LS[LibraryService]
        PM[PluginManager]
        PC[PluginCatalog]
        GL[GameLauncher]
        ST[LibraryStore]
    end

    subgraph PL["プラグイン（%AppData%/GameCont/plugins）"]
        S1["対応アプリ<br/>Steam、Epic Games、GOG<br/>Ubisoft Connect、Battle.net"]
        V1["ビュー<br/>カード、タイル、リスト"]
        F1["検索と絞り込み<br/>検索、絞り込み、フィルターセット"]
        I1["ゲームの情報<br/>IGDB"]
    end

    subgraph API["GameCont.PluginApi"]
        IF["IGameScanner / IGameView / IGameFilter<br/>IMetadataProvider / IPluginSettings"]
        G["Game / Tag など（Models）"]
    end

    MW --> LS
    MW --> GL
    MW --> FL
    MW --> EW
    MW --> PW
    PW --> PM
    PW --> PC
    LS --> PM
    LS --> ST
    PM -- 読み込んで使う --> PL
    PL -- 実装する --> API
    PC --> GH[("GitHub<br/>一覧（Pages）と zip（Releases）")]
    ST --> JSON[("library.json、tags.json<br/>settings.json")]
    F1 --> FJ[("filters.json")]
    S1 --> OS[("レジストリ<br/>ランチャーの設定ファイル")]
    I1 --> IG[("IGDB API")]
```
本体も PluginApi を使いますが、図では矢印を省略しています。

## 各レイヤーの役割

| レイヤー | 役割 | 主なクラス |
| --- | --- | --- |
| [UI](ui.md) | 画面の表示と、ユーザー操作の受け付け | `MainWindow`、`EditGameWindow` |
| [Services](services.md) | ライブラリの管理、保存、ゲームの起動 | `LibraryService`、`LibraryStore`、`TagService`、`GameLauncher`、`PluginManager` |
| [プラグイン](plugins.md) | ストアへの対応、一覧の見せ方、検索と絞り込み、ゲームの情報の取得 | `IGameScanner`、`IGameView`、`IGameFilter`、`IMetadataProvider` の実装 |
| [Models](models.md) | ゲームのデータと、画面表示用の値 | `Game`、`Tag`、`FilterCondition`、`PlatformInfo` |

## 設計上のポイント

### 画面の更新はデータバインディングで行う

`Game` は `INotifyPropertyChanged` を実装しているので、お気に入りやプレイ中の状態を変えると、対応するカードの表示が自動で更新されます。一覧の絞り込みと並び替えは、WPF の `ICollectionView` に任せています（[UI](ui.md) 参照）。

### 本体以外はプラグインにする

本体は、どのストア、ビュー、絞り込みがあるかを知りません。`PluginManager` が読み込んだプラグインを、インターフェイスを通して順に使うだけです。どれが無くても動き、ビューが無ければ一覧を出さず、絞り込みが無ければすべてのゲームを出します。新しいストアやビューは、本体を変えずに追加できます（[拡張方法](extending.md) 参照）。

プラグインごとに別の `AssemblyLoadContext` で読み込むので、使うライブラリの版がプラグインどうしで違っても混ざりません。約束（`PluginApi`）が合わないプラグインは、`apiVersion` で見分けて読み込みません。
### スキャンは UI を止めずに行う

スキャンはレジストリやファイルを読むため時間がかかることがあります。スキャナーはバックグラウンドスレッドで実行し、結果の統合だけを UI スレッドで行います（[主要な処理の流れ](flows.md) 参照）。

### ユーザーのデータとインストール情報を分ける

`Game` のプロパティは、スキャンのたびに上書きされる「インストール情報」と、ユーザーが付けた「ユーザーデータ」（お気に入り、表示名の変更、プレイ記録など）に分かれています。再スキャンしてもユーザーデータは消えません（[データ保存形式](data.md) 参照）。

## セキュリティ上の配慮

GameCont はゲームを起動するアプリなので、**読み込んだ情報をもとに意図しないプログラムを実行しないこと**を重視しています。

### 何を信頼するか

| 情報源 | 書き込める人 | 扱い |
| --- | --- | --- |
| `library.json`（`%AppData%`） | あなた自身だけ | 信頼する。ここを書き換えられる攻撃者は、すでにあなたの権限で何でもできるため |
| 配布元の一覧にあるプラグイン | 各プラグインの作者 | GameCont の開発者がソースコードを確認して載せたものとして信頼する。`https://` でだけ取得し、SHA-256 を照合する |
| ファイルから追加したプラグイン | 作った人 | 確認画面で、信頼できるか尋ねる |
| `HKLM` のレジストリ（GOG、Ubisoft、Battle.net） | 管理者だけ | 信頼する |
| Steam のフォルダー、Epic のマニフェスト（`ProgramData`） | 一般ユーザーも書き込めることがある | **信頼しない**。起動 URI に入れる値を検証・エスケープする |

### 対策の一覧

| 対策 | 場所 |
| --- | --- |
| Steam の `appid` と Ubisoft の ID が数字だけか確認してから起動 URI に入れる | `SteamScanner`、`UbisoftScanner` |
| Epic のマニフェストの値を URI 用にエスケープする | `EpicScanner` |
| 起動するのは、ストアの情報に明記された実行ファイルだけ。推測した実行ファイルはアイコン表示にだけ使う | `BattleNetScanner`、`ScannerUtil` |
| カバー画像は `https://` とこの PC のファイルだけを読み込む（`http://` の盗聴・改ざんと、共有フォルダー経由の認証情報の送信を防ぐ） | `CoverConverter`、`EditGameWindow` |
| IGDB の認証情報を DPAPI で暗号化して保存し、通信は `https://` だけで行う | `IgdbCredentialStore`、`IgdbClient` |
| P/Invoke で使う DLL を System32 からだけ読み込む（DLL の植え付けを防ぐ） | `AssemblySecurity.cs` |
| プラグインは `https://` でだけ取得し、SHA-256 が一覧と違うもの、フォルダーの外に書き込むもの、ID や DLL の名前がおかしいものを入れない（一覧も同じ配布元にあるので、配布元そのものが乗っ取られた場合は防げない） | `PluginCatalog`、`PluginManager` |
| JSON は決まった型にだけ読み込む（任意の型を作らない） | `DataFile` |
| アプリ本体と公式のプラグインで外部の NuGet パッケージを使わない（依存パッケージの脆弱性を持ち込まない） | プロジェクト全体 |
