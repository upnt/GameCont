# 5. データ保存形式

## 保存場所

| ファイル | 内容 |
| --- | --- |
| `%AppData%\GameCont\library.json` | ライブラリ本体 |
| `%AppData%\GameCont\filters.json` | フィルターセットのプラグインが保存する木の一覧（`Trees`。無ければ、以前の `classification.json` か `collections.json` から引き継ぐ） |
| `%AppData%\GameCont\tags.json` | タグの名前変更・統合（`Aliases`）と、すべてのゲームから外したタグ（`Hidden`） |
| `%AppData%\GameCont\settings.json` | 選んでいるビュー（`View`）、ビューごとの設定（`ViewSettings`）、以前の版からの更新を見分ける番号（`Layout`） |
| `%AppData%\GameCont\plugins\<ID>\` | 追加したプラグイン。1 つにつき 1 フォルダー |
| `%AppData%\GameCont\igdb.dat` | IGDB プラグインの認証情報（暗号化済み。ほかの PC やユーザーでは復号できない） |
| 各ファイル名 + `.tmp` | 保存中だけ作られる一時ファイル（通常は残らない） |
| 各ファイル名 + `.broken` | 読み込みに失敗したときの退避コピー |

`%AppData%` は通常 `C:\Users\<ユーザー名>\AppData\Roaming` です。環境変数 `GAMECONT_DATA_DIR` で別の場所に変えられます（開発用）。データはこの PC の中にだけ保存します。外部と通信する内容は[通信するとき](supported-apps.md#通信するとき)を参照してください。

## library.json の形式

`Game` の配列を JSON で保存します。表示用のプロパティ（`[JsonIgnore]` を付けたもの）は保存しません。

```json
[
  {
    "Id": "steam:570",
    "Platform": "Steam",
    "IsManual": false,
    "AddedAt": "2026-12-22T10:15:30.1234567+09:00",
    "Name": "Dota 2",
    "CustomName": null,
    "InstallPath": "C:\\Program Files (x86)\\Steam\\steamapps\\common\\dota 2 beta",
    "Arguments": null,
    "WorkingDirectory": null,
    "LaunchUri": "steam://rungameid/570",
    "ExecutablePath": null,
    "IconPath": null,
    "CoverUrl": "https://cdn.cloudflare.steamstatic.com/steam/apps/570/header.jpg",
    "CustomCover": null,
    "AddedTags": [ { "Kind": "Manual", "Name": "あとで遊ぶ" } ],
    "RemovedTags": [],
    "Igdb": { "GameId": 2963, "MatchedName": "Dota 2", "Tags": [ "..." ] },
    "PlayerCount": null,
    "IsFavorite": true,
    "IsHidden": false,
    "LastPlayed": "2026-12-21T22:04:11.5550000+09:00",
    "PlayCount": 12,
    "PlaySeconds": 0
  },
  {
    "Id": "manual:3f2b9c0e8d7a4e51b6c2a9f0e1d3c4b5",
    "Platform": "エミュレーター",
    "IsManual": true,
    "Name": "Dolphin",
    "ExecutablePath": "D:\\Emulators\\Dolphin\\Dolphin.exe",
    "...": "（以下省略）"
  }
]
```

上の例は説明用です。実際のファイルの値は環境によって変わります。

## 項目

| 項目 | 型 | 再スキャン時 | 内容 |
| --- | --- | --- | --- |
| `Id` | 文字列 | 変更しない | 一意な ID（[ID の付け方](models.md#id-の付け方)） |
| `Platform` | 文字列 | 変更しない | プラットフォーム名 |
| `IsManual` | 真偽値 | 変更しない | 手動で追加したゲームか |
| `AddedAt` | 日時 | 変更しない | ライブラリに追加した日時 |
| `Name` | 文字列 | 上書き | ゲーム名（ストアの登録名） |
| `InstallPath` | 文字列 | 上書き | インストールフォルダー |
| `ExecutablePath` | 文字列 | 上書き | 直接起動する実行ファイル |
| `Arguments` | 文字列 | 上書き | 起動引数 |
| `WorkingDirectory` | 文字列 | 上書き | 作業フォルダー |
| `LaunchUri` | 文字列 | 上書き | 起動 URI（あれば実行ファイルより優先） |
| `IconPath` | 文字列 | 上書き | アイコンを取り出すファイル |
| `CoverUrl` | 文字列 | 上書き | ストアのカバー画像 |
| `CustomName` | 文字列 | 保持 | ユーザーが付けた表示名 |
| `CustomCover` | 文字列 | 保持 | ユーザーが設定したカバー画像（URL またはファイル） |
| `AddedTags` / `RemovedTags` | タグの配列 | 保持 | ユーザーが足したタグ / 外したタグ |
| `Igdb` | オブジェクト | 保持 | IGDB から取得した情報 |
| `PlayerCount` | 文字列 | 保持 | ユーザーが入力した遊べる人数（`1, 4`、`2-4`、`8+` など） |
| `IsFavorite` | 真偽値 | 保持 | お気に入り |
| `IsHidden` | 真偽値 | 保持 | 非表示 |
| `LastPlayed` | 日時 | 保持 | 最後に GameCont から起動した日時 |
| `PlayCount` | 整数 | 保持 | GameCont から起動した回数 |
| `PlaySeconds` | 整数 | 保持 | 計測したプレイ時間（秒） |

> [!WARNING]
> アンインストールされた自動検出のゲームは、再スキャンのときにライブラリから削除されます。そのゲームのお気に入りやプレイ記録も一緒に消えます（[既知の制限](limitations.md)）。プラグインを削除しただけなら、ゲームは残ります。

## バックアップと移行

- アプリを終了した状態で `%AppData%\GameCont` をフォルダーごとコピーすれば、バックアップになります。
- 別の PC に移すときは、同じ場所にコピーします（IGDB の設定だけは入力し直します）。自動検出のゲームは、移行先でインストールされていれば次のスキャンで情報が更新されます。インストールされていなければ削除されます。
