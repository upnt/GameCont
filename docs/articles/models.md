# Models（データ）

`Models/` には、ゲームのデータと画面表示用の補助クラスがあります。

## Game

ゲーム 1 本分のデータです（`Models/Game.cs`）。`INotifyPropertyChanged` を実装していて、値が変わると画面に通知します。

### ID の付け方

`Id` は「プラットフォーム名の接頭辞 + ストア内で一意な値」です。再スキャンで同じゲームかどうかを判定するのに使うため、**同じゲームなら毎回同じ値になる**必要があります。

| プラットフォーム | 形式 | 値の取得元 |
| --- | --- | --- |
| Steam | `steam:<appid>` | `appmanifest_*.acf` の `appid` |
| Epic Games | `epic:<AppName>` | マニフェストの `AppName` |
| GOG | `gog:<gameID>` | レジストリの `gameID` |
| Ubisoft Connect | `ubisoft:<インストールID>` | レジストリのキー名 |
| Battle.net | `battlenet:<アンインストールキー名>` | レジストリのキー名 |
| 手動追加 | `manual:<GUID>` | 追加時に生成 |

### プロパティの分類

| 分類 | プロパティ | 保存 | 再スキャン時 |
| --- | --- | --- | --- |
| 識別情報 | `Id`、`Platform`、`IsManual`、`AddedAt` | ○ | 変更しない |
| インストール情報 | `Name`、`InstallPath`、`ExecutablePath`、`Arguments`、`WorkingDirectory`、`LaunchUri`、`IconPath`、`CoverUrl` | ○ | 上書きする（`UpdateFrom`） |
| ユーザーデータ | `CustomName`、`CustomCover`、`IsFavorite`、`IsHidden`、`AddedTags`、`RemovedTags`、`PlayerCount`、`LastPlayed`、`PlayCount`、`PlaySeconds` | ○ | 保持する |
| 取得した情報 | `Igdb`（IGDB の ID、タグ、最大人数） | ○ | 保持する |
| 表示用（計算値） | `DisplayName`、`DisplayCover`、`Initial`、`PlatformBrush`、`Icon`、`IsRunning` | ×（`[JsonIgnore]`） | — |

自動検出されたゲームの名前を変えると、`Name` ではなく `CustomName` に保存します。こうすることで、スキャンで `Name` が上書きされてもユーザーが付けた名前が残ります。カバー画像の `CustomCover` も同じ考え方です。

### 表示用プロパティ

| プロパティ | 内容 |
| --- | --- |
| `DisplayName` | `CustomName` があればそれを、なければ `Name` を返す |
| `DisplayCover` | `CustomCover`、`CoverUrl`、`Igdb.CoverUrl` のうち、最初にあるものを返す |
| `Initial` | 表示名の先頭 1 文字。アイコンが無いときにカードに大きく表示する |
| `PlatformBrush` | プラットフォームの色（`PlatformInfo.GetBrush`） |
| `Icon` | `IconPath`（なければ `ExecutablePath`）から取り出したアイコン。初めて参照されたときに読み込む |
| `IsRunning` | GameCont から直接起動したプロセスが動いている間 `true` |

`ExecutablePath` や `IconPath` が変わると、読み込み済みのアイコンを破棄して再読み込みします。

最終プレイ日時（`LastPlayed`）、起動回数（`PlayCount`）、プレイ時間（`PlaySeconds`）は記録だけしていて、画面には表示しません。値は GameCont から起動した分だけで、Steam などのストアで遊んだ記録は含みません。

## Tag

ゲームに付くタグです（`Models/Tag.cs`）。種類（`TagKind`）と名前の組で、同じタグかどうかを決めます。

ゲームに適用されるタグは `Game.GetTags()` が毎回計算します。

1. 状態（お気に入り・非表示・手動追加）
2. 自動で付くタグ（プラットフォーム、IGDB、プレイ人数）に名前変更のルール（`TagRules.Aliases`）を適用し、外したもの（`TagRules.Hidden`、`RemovedTags`）を除いたもの
3. ユーザーが足したタグ（`AddedTags`）

`TagInfo` は種類の表示名と、IGDB の英語名を日本語にする翻訳表を持ちます。

## FilterSet と FilterForest

`FilterSet` は、名前を付けて保存した絞り込み条件です（`Models/FilterSet.cs`）。

| プロパティ | 内容 |
| --- | --- |
| `Conditions`、`MatchAll` | 条件の並びと、「かつ」「または」のどちらで組み合わせるか |
| `Children` | 子のフィルターセット。並び順は表示だけに使う |
| `Other` | どの子にも当てはまらないゲームを入れる「その他」。必要になるまで作らない |
| `IsExpanded` | サイドバーで開いているか |

`FilterCondition` は、タグの一覧と `ConditionOperator`（`Any` / `All` / `None`）の組です。`Items` を持つものはグループとして扱います。

`FilterForest` は木の一覧（`Trees`）です（`Models/FilterForest.cs`）。木そのものも、条件を持たない `FilterSet` で表します。`Build` は各階層で次のように分けます。

- 条件を満たすフィルターセット**すべて**にゲームを入れる
- どれも満たさなければ「その他」に入れる
- 子の階層は、親に入ったゲームだけを対象に同じことを繰り返す

## TreeItem

サイドバーの項目 1 つ分です（`Models/TreeItem.cs`）。`FilterForest.Build` が作り、当てはまるゲーム（`Games`）と件数を持ちます。「すべてのゲーム」、木（`IsTree`）、フィルターセット、「その他」（`IsOther`）があります。

## PlatformInfo

プラットフォーム名の定数、表示色、並び順をまとめた静的クラスです（`Models/PlatformInfo.cs`）。

- **定数**：`Steam`、`Epic`、`Gog`、`Ubisoft`、`BattleNet`、`Other`（「その他」）。
- **色**：主なプラットフォームには固定の色を割り当てます。それ以外の名前（手動追加で自由に入力されたもの）は、名前から計算したハッシュ値でパレットの色を選びます。同じ名前なら毎回同じ色になります。ブラシは作成時に `Freeze` してキャッシュします。
- **並び順**（`Ordered`）：Steam → Epic Games → GOG → Ubisoft Connect → Battle.net → その他の名前（五十音・アルファベット順）→「その他」の順に並べます。
