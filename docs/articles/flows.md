# 4. 主要な処理の流れ

## アプリ起動とスキャン

アプリを起動すると、保存済みのライブラリをすぐに表示し、そのあとバックグラウンドでスキャンします。スキャンを待たずに一覧が出るので、起動が速く感じられます。

```mermaid
sequenceDiagram
    autonumber
    participant MW as MainWindow
    participant LS as LibraryService
    participant ST as LibraryStore
    participant SC as Scanners
    participant FS as レジストリ / ファイル

    MW->>LS: Load()
    LS->>ST: Load()
    ST-->>LS: 保存済みのゲーム一覧
    MW->>MW: 一覧を表示（RefreshAll）
    Note over MW: ウィンドウ表示完了（Loaded）
    MW->>LS: ScanAsync()
    LS->>SC: Task.Run で全スキャナーを実行
    SC->>FS: インストール情報を読む
    FS-->>SC: 
    SC-->>LS: 見つかったゲーム / エラー
    Note over LS: UI スレッドで統合<br/>既存→UpdateFrom / 新規→追加 / 消えた→削除
    LS->>ST: Save()
    LS-->>MW: ScanResult
    MW->>MW: ステータス表示、一覧を更新
```

IGDB を設定しているときは、スキャンのあとに、まだタグを取得していないゲームのタグを取得します（`IgdbTagService.FetchMissingAsync`）。

統合のルールは [Services の LibraryService](services.md#スキャン結果の統合ルール) を参照してください。

## ゲームの起動とプレイ時間の計測

```mermaid
sequenceDiagram
    autonumber
    actor U as ユーザー
    participant MW as MainWindow
    participant GL as GameLauncher
    participant P as ゲームのプロセス
    participant LS as LibraryService

    U->>MW: ダブルクリック / 「▶ プレイ」
    MW->>MW: すでにプレイ中なら中止
    MW->>GL: Launch(game)
    alt 起動 URI がある（Steam、Epic、Ubisoft など）
        GL->>GL: URI を開く（ランチャーが起動）
        GL-->>MW: null
    else 実行ファイル（GOG、Battle.net、手動追加）
        GL->>P: Process.Start
        GL-->>MW: Process
    end
    MW->>MW: LastPlayed = 現在時刻、PlayCount + 1
    opt Process が返ってきた
        MW->>MW: IsRunning = true（「プレイ中」バッジ）
        P--)MW: 終了（Exited イベント）
        MW->>MW: PlaySeconds += 起動から終了までの秒数<br/>IsRunning = false
        MW->>LS: Save()
    end
    MW->>LS: Save()
```

- 起動に失敗したとき（実行ファイルが無いなど）は、エラーメッセージを表示します。起動回数は増やしません。
- `Exited` イベントはバックグラウンドスレッドで発生するため、`Dispatcher.Invoke` で UI スレッドに戻してから値を更新します。
- URI で起動したゲームは、GameCont からはプロセスがわからないため、プレイ時間を測りません（[既知の制限](limitations.md)）。

## ゲームの追加と編集

```mermaid
flowchart TD
    A["「＋ ゲームを追加」<br/>またはファイルをドロップ"] --> B[EditGameWindow を開く]
    R["カードを右クリック → 編集"] --> B
    B --> C{保存した？}
    C -- いいえ --> Z[何もしない]
    C -- はい --> D{新規追加？}
    D -- はい --> E["LibraryService.Add<br/>（ID は manual:GUID）"]
    D -- いいえ --> F[LibraryService.Save]
    E --> G[一覧とサイドバーを更新]
    F --> G
```
