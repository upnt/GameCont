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

## インストーラー

- .NET を同梱した x64 版です。管理者権限なしで `%LocalAppData%\Programs\GameCont` に入ります。
- 新しい版は、そのまま上書きでインストールします。
- アンインストールしても `%AppData%\GameCont` のライブラリは残ります。
- インストール時に、GameCont と .NET のライセンスへの同意画面を出します。ライセンスの文書は `licenses` フォルダーに入ります。元の文章は `installer/licenses/` にあります。
- 署名していないので、SmartScreen の警告が出ることがあります。「詳細情報」→「実行」で進めます。

手元で作るときは、[Inno Setup 6](https://jrsoftware.org/isinfo.php) と PowerShell 7 が必要です。

```powershell
./installer/build.ps1 -Version 0.1.0   # artifacts/ に出力
```
