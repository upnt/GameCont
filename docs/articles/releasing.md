# リリース

タグを push すると、GitHub Actions がインストーラーを作り、下書きの Release に載せます。公開は手動です。

## 規則

- `main` は常にリリースできる状態に保ち、変更は PR で入れます。
- 番号は `v1.2.3` の形です。設定や保存データの互換が切れるなら 1 桁目、機能追加は 2 桁目、修正は 3 桁目を上げます。最初は `v0.1.0` とし、保存形式が落ち着いたら `v1.0.0` にします。
- 試用版は `v0.2.0-beta.1` のようにします（Pre-release になります）。
- 番号はタグだけで決まります。`GameCont.csproj` は書き換えません。
- 公開したタグは作り直しません。問題があれば次の番号を出します。

## 手順

```powershell
git switch main
git pull
git tag v0.1.0
git push origin v0.1.0
```

1. Actions の **Release** が終わるのを待ちます。タグの形が違うときや、`main` に含まれないコミットのときは失敗します。
2. Releases の下書きを開き、自動生成されたノートを整えます。PR に `enhancement` / `bug` のラベルがあると見出しが分かれ、`skip-changelog` を付けた PR は載りません。
3. **Publish release** を押します。

公開前に失敗したときは、下書きとタグを消し、直してから同じ番号でやり直せます。

## プラグイン

プラグインは、本体とは別にリリースします。

| リポジトリ | 内容 |
| --- | --- |
| [GameCont-plugins](https://github.com/upnt/GameCont-plugins) | アプリに出る一覧。登録は PR で行い、GitHub Pages で公開する |
| `GameCont-plugin-<ID>` | 公式のプラグイン。1 つにつき 1 リポジトリ |
| [GameCont-plugin-template](https://github.com/upnt/GameCont-plugin-template) | 新しいプラグインのひな形 |

1. プラグインの `src/plugin.json` の `version` を上げ、同じ番号のタグを push します。zip が Release に載ります。
2. GameCont-plugins で `./register.ps1 upnt/GameCont-plugin-<ID> <版>` を実行し、PR を出してマージします。
3. 公開の承認をすると、今の GameCont を使っている人に届きます。

## PluginApi

プラグインが参照する `GameCont.PluginApi` は、nuget.org には公開せず、パッケージのファイルを各リポジトリ（公式のプラグインとひな形）の `lib/` に置いています。

1. 公開メンバーを足したり変えたりしたら、`PluginApiInfo.Version`、`PackageVersion` の 1 桁目、`PluginApi/build/GameCont.PluginApi.targets` の番号をそろえて上げます（ずれるとテストが失敗します）。ほかの変更では、`PackageVersion` の 2 桁目以降だけを上げます。同じ番号のまま中身を変えると、PC に残った古いものが使われます。
2. `main` に入ったあとで、パッケージを作ります。

   ```powershell
   dotnet pack PluginApi -c Release -p:ContinuousIntegrationBuild=true -o artifacts/nuget
   ```

3. 新しい番号を使うリポジトリで、`lib/` のファイルを入れ替え、`.csproj` の `Version` と `plugin.json` の `apiVersion` を合わせます。古い GameCont では「更新してください」と表示され、入れられなくなります。**先に、対応した GameCont を公開します。**

nuget.org に公開することにしたら、各リポジトリの `lib/` と `nuget.config` を消すだけで移れます。
## インストーラー

- .NET を同梱した x64 版です。管理者権限なしで `%LocalAppData%\Programs\GameCont` に入ります。
- 新しい版は、そのまま上書きでインストールします。
- 最初に入れるプラグインを選べます。標準（Steam、Epic Games、IGDB、カード）、プラグインなし、個別の選択があります。中身は、作るときに GameCont-plugins の一覧から取った最新の版です。
- プラグインを置くのは、`%AppData%\GameCont\plugins` がまだ無いときだけです。すでにあれば選択画面を出さず、触りません。アプリで削除したものが戻ったり、更新したものが古くなったりするのを防ぐためです。
- 選べるものを変えるときは、`GameCont.iss` の `[Components]` と `[Files]` を変えます。
- 画面を出さずに入れるときは、`/TYPE=standard`、`/TYPE=none`、`/COMPONENTS=steam,cards,search` のように選べます。
- アンインストールしても `%AppData%\GameCont` のライブラリとプラグインは残ります。
- インストール時に、GameCont と .NET のライセンスへの同意画面を出します。ライセンスの文書は `licenses` フォルダーに入ります。元の文章は `installer/licenses/` にあります。
- 署名していないので、SmartScreen の警告が出ることがあります。「詳細情報」→「実行」で進めます。

手元で作るときは、[Inno Setup 6](https://jrsoftware.org/isinfo.php) と PowerShell 7 が必要です。

```powershell
./installer/build.ps1 -Version 0.1.0   # artifacts/ に出力
./installer/build.ps1 -Version 0.1.0 -PluginCatalog <手元の plugins.json>
```
