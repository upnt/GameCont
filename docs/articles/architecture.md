# 2. 全体構成

GameCont は 4 つのレイヤーに分かれています。上のレイヤーは下のレイヤーを呼び出しますが、下から上は呼び出しません。

```mermaid
flowchart TD
    subgraph UI["UI（画面）"]
        MW[MainWindow]
        EW[EditGameWindow]
        FW[FilterSetEditorWindow]
        TW[TagManagerWindow]
        CC[CoverConverter]
    end

    subgraph SV["Services（処理）"]
        LS[LibraryService]
        GL[GameLauncher]
        ST[LibraryStore]
        IH[IconHelper]
        TS[TagService]
        IG[IgdbTagService]
    end

    subgraph SC["Scanners（ゲーム検出）"]
        S1[SteamScanner]
        S2[EpicScanner]
        S3[GogScanner]
        S4[UbisoftScanner]
        S5[BattleNetScanner]
    end

    subgraph MD["Models（データ）"]
        G[Game]
        F["FilterForest / FilterSet"]
        T[Tag]
        P[PlatformInfo]
    end

    MW --> LS
    MW --> GL
    MW --> EW
    MW --> FW
    MW --> TW
    MW --> IG
    TW --> TS
    IG --> API[("IGDB API<br/>（設定したときだけ）")]
    LS --> SC
    LS --> ST
    ST --> JSON[("library.json<br/>filters.json<br/>tags.json")]
    SC --> OS[("レジストリ<br/>ランチャーの設定ファイル")]
    GL --> L[("各ストアのランチャー<br/>ゲームの実行ファイル")]
    G -. アイコン取得 .-> IH
    SC ~~~ MD
```

Models（データ）はすべてのレイヤーから使われるため、図では矢印を省略しています。

## 各レイヤーの役割

| レイヤー | 役割 | 主なクラス |
| --- | --- | --- |
| [UI](ui.md) | 画面の表示と、ユーザー操作の受け付け | `MainWindow`、`EditGameWindow` |
| [Services](services.md) | ライブラリの管理、保存、ゲームの起動 | `LibraryService`、`LibraryStore`、`TagService`、`IgdbTagService`、`GameLauncher` |
| [Scanners](scanners.md) | 各ストアのインストール情報からゲームを見つける | `IGameScanner` の実装 5 つ |
| [Models](models.md) | ゲームのデータと、画面表示用の値 | `Game`、`Tag`、`FilterForest`、`PlatformInfo` |

## 設計上のポイント

### 画面の更新はデータバインディングで行う

`Game` は `INotifyPropertyChanged` を実装しているので、お気に入りやプレイ中の状態を変えると、対応するカードの表示が自動で更新されます。一覧の絞り込みと並び替えは、WPF の `ICollectionView` に任せています（[UI](ui.md) 参照）。

### スキャナーは差し替え・追加しやすくする

ストアごとの検出処理は `IGameScanner` インターフェイスで統一しています。`LibraryService` はどのストアかを意識せずにスキャナーを順に呼び出し、結果を統合します。新しいストアに対応するときは、スキャナーを 1 つ追加して登録するだけで済みます（[拡張方法](extending.md) 参照）。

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
| JSON は決まった型にだけ読み込む（任意の型を作らない） | `LibraryStore` |
| アプリ本体で外部の NuGet パッケージを使わない（依存パッケージの脆弱性を持ち込まない） | プロジェクト全体 |
