# UI（画面）

画面は WPF で作っています。使い方は [タグとフィルターセット](filters.md) にまとめ、ここでは作りを説明します。

| ウィンドウ | 役割 |
| --- | --- |
| `MainWindow` | メイン画面 |
| `EditGameWindow` | ゲームの追加・編集（タグ、遊べる人数、IGDB との照合を含む） |
| `FilterSetEditorWindow` | フィルターセットの条件の編集 |
| `TagManagerWindow` | ライブラリ全体のタグの名前変更・統合・削除 |
| `SettingsWindow` | IGDB の設定、バージョンの表示 |
| `IgdbMatchWindow` | IGDB の候補から選び直す |
| `NewTagWindow`、`RenameTagWindow`、`TextInputWindow` | 名前などを入力する小さなダイアログ |

`TagPicker` は、タグを検索しながら選ぶ部品です。メイン画面の絞り込み、条件の編集、ゲームの編集で使います。

## MainWindow

| 領域 | 部品 | 内容 |
| --- | --- | --- |
| すべてのゲーム | `AllList`（ListBox） | 常に 1 項目だけ |
| フィルターセット | `NodeTree`（TreeView） | ツリー、フィルターセット、「その他」（[TreeItem](models.md#treeitem)） |
| ヘッダー | `TitleText`、`CountText`、`SearchBox` | 選んでいる項目の道筋、表示件数、検索欄 |
| 絞り込み | `FilterButton`、`ChipList`、`QuickActions` | 選んだタグのチップと、保存のボタン |
| ゲーム一覧 | `GameList`（ListBox + WrapPanel） | カードを折り返して並べる |
| ステータスバー | `StatusText` | スキャンや IGDB の結果、起動・終了のお知らせ |

### 一覧の絞り込み

`LibraryService.Games` から `ICollectionView` を作り、名前順に並べています。表示するのは、次をすべて満たすゲームです（`Matches`）。

1. サイドバーで選んだ項目に入っている（`TreeItem.Games`）。「すべてのゲーム」とツリーでは、非表示でないすべて。
2. 絞り込みのチップをすべて満たす。
3. 検索語が `DisplayName` か `Name` に含まれる（大文字と小文字は区別しない）。

### サイドバーの更新

`RefreshFilters` は、ゲームやタグが変わるたびに `FilterForest.Build` で木を作り直します。選択は `TreeItem.Key` で保ちます。作り直し中に選択変更のイベントが走らないよう、`_updatingFilters` で止めています。

並べ替えのドラッグは、同じ階層の中だけで受け付けます。入る位置は `FindDropPosition` で求め、青い線（`DropLine`）で示します。

### ゲームカード

カード（`GameCard` テンプレート）の上半分は、次の層を重ねて作っています。

```mermaid
flowchart BT
    A["① プラットフォーム色の薄い背景"] --> B["② 頭文字（アイコンが無いときだけ）"]
    B --> C["③ 実行ファイルのアイコン"]
    C --> D["④ カバー画像（あれば全面を覆う）"]
    D --> E["⑤ マウスを乗せたときの暗い膜と「▶ プレイ」ボタン"]
    E --> F["⑥ 「プレイ中」バッジ と ★ボタン"]
```

カバー画像が読み込めないときは④が透明になり、②③が見えます。画像の有無で表示を切り替える処理は書いていません。

**削除**の動きは、ゲームの種類で変わります。

- **手動で追加したゲーム**：確認してからライブラリから削除します。
- **自動検出されたゲーム**：削除しても次のスキャンでまた見つかるので、代わりに非表示にするかを尋ねます。

### キーボードとドラッグ＆ドロップ

| 操作 | 処理 |
| --- | --- |
| Ctrl+F | 検索欄にフォーカス |
| Esc（検索欄で） | 検索語を消す |
| F5 | 再スキャンと、IGDB から未取得のタグの取得 |
| ファイルをドロップ | ファイルごとに追加ダイアログを開く（一度に最大 10 個） |
| サイドバーの項目をドラッグ | 同じ階層の中で表示順を並べ替える（Esc で取り消し） |

## EditGameWindow

| モード | 編集できる項目 |
| --- | --- |
| 新規追加 / 手動追加したゲームの編集 | すべて |
| 自動検出されたゲームの編集 | 表示名、カバー画像、タグ、遊べる人数、IGDB との照合 |

- **名前の自動入力**：実行ファイルを選ぶと、ファイルのバージョン情報の製品名（`ProductName`）を名前の欄に入れます。製品名が `Unreal`、`Unity`、`Bootstrap`、`Launcher` を含む場合はゲーム名ではないことが多いため、ファイル名を使います。
- **入力チェック**：名前は必須です。実行ファイルか起動 URI のどちらかが必要です。カバー画像は `https://` の URL か、この PC 上の画像ファイルだけを受け付けます（[CoverConverter](services.md#coverconverter) と同じ判定）。

## テーマ

色とスタイルは `App.xaml` にまとめています。

| リソース名 | 色 | 用途 |
| --- | --- | --- |
| `BgBrush` | `#0F1115` | 画面の背景 |
| `SidebarBrush` | `#15181E` | サイドバー |
| `CardBrush` | `#1C2028` | カード |
| `InputBrush` | `#1A1E26` | 入力欄 |
| `BorderBrush` | `#2A303C` | 枠線 |
| `TextBrush` | `#E8EAED` | 文字 |
| `MutedBrush` | `#8B93A1` | 補足の文字 |
| `AccentBrush` | `#4C8DFF` | 強調（ボタン、選択中） |

タイトルバーは `WindowTheme.UseDarkTitleBar` でダークモードにしています。

## 例外処理

`App.xaml.cs` で `DispatcherUnhandledException` を受け取り、メッセージボックスを表示してアプリを継続させます。想定外のエラーでアプリが突然終了し、プレイ時間などの記録が失われるのを防ぐためです。
