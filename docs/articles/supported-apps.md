# 対応アプリと読み取る情報

GameCont が自動で読み込むのは、[プラグイン](plugins.md)を追加したアプリで、**この PC にインストールしたゲーム**です。配布しているのは次の 5 つです。

| アプリ | 提供元 | 読み取るもの | 起動のしかた |
| --- | --- | --- | --- |
| Steam | Valve | Steam フォルダーのゲーム一覧（`libraryfolders.vdf`、`appmanifest_*.acf`）と、保存済みのカバー画像 | Steam を通して起動 |
| Epic Games Launcher | Epic Games | ランチャーのインストール記録（`Manifests\*.item`）と、カバー画像の URL（`Catalog\catcache.bin`） | Epic Games Launcher を通して起動 |
| GOG | GOG | レジストリのインストール記録 | ゲームを直接起動 |
| Ubisoft Connect | Ubisoft | レジストリのインストール記録 | Ubisoft Connect を通して起動 |
| Battle.net | Blizzard Entertainment | Windows のアンインストール情報 | ゲームを直接起動 |

動作を確認できているのは Steam と Epic Games です。GOG、Ubisoft Connect、Battle.net は、まだ実際の環境で確認していません（[既知の制限](limitations.md)）。

上の表に無いもの（Xbox / Microsoft Store、EA app、Amazon Games、itch.io、Riot Client、エミュレーターなど）は自動では読み込みません。実行ファイル、ショートカット、起動 URI を指定して、手動で追加できます。

## 読み取らないもの

- 各アプリのアカウント、パスワード、購入履歴、フレンド
- 持っているだけで、この PC にインストールしていないゲーム
- 各アプリで記録されたプレイ時間や実績

各アプリの設定やファイルは書き換えません。

## 通信するとき

| 相手 | いつ | 送るもの |
| --- | --- | --- |
| Steam の画像サーバー | カバー画像が PC に保存されていない Steam のゲームを表示するとき | 画像の URL（Steam のアプリ ID を含む） |
| Epic Games の画像サーバー | Epic Games のゲームを表示するとき | 画像の URL |
| IGDB の画像サーバー | IGDB を有効にしていて、ストアの画像が無いゲームを表示するとき | 画像の URL |
| 指定した画像のサーバー | カバー画像に `https://` の URL を設定したとき | その URL |
| GitHub | 「プラグイン」の画面を開いたときと、プラグインを追加・更新するとき | なし（一覧と zip を受け取るだけ） |
| Twitch / IGDB | [IGDB のプラグインを設定した](igdb.md)ときだけ | あなたのクライアント ID とシークレット（認証用）、ゲーム名、Steam のアプリ ID |

これ以外の通信はしません（配布元の一覧に無いプラグインをファイルから追加した場合は、そのプラグインによります）。ライブラリやプレイ記録は、この PC の `%AppData%\GameCont` にだけ保存します。

## 各社との関係

GameCont は個人が開発しているアプリです。Valve、Epic Games、GOG、Ubisoft、Blizzard Entertainment、Twitch（IGDB）、Microsoft とは関係がなく、各社の承認や後援を受けたものではありません。

アプリ名やゲーム名は各社の商標または登録商標で、対応しているアプリを示すためだけに使っています。アプリに表示されるゲームの画像やアイコンの権利は、それぞれの権利者にあります。
