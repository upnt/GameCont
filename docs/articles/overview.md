# 1. 概要

## 目的

PC ゲームはストア（ランチャー）ごとにライブラリが分かれていて、遊ぶゲームを探すたびに複数のアプリを行き来する必要があります。GameCont は、PC にインストールされたゲームを**ストアをまたいでひとつのライブラリにまとめ、同じ操作で起動できるようにする**ことを目的にしています。

設計の方針は次のとおりです。

- **ストアのアカウントに接続しない。** ゲームの検出にはログインや API キーを使わず、PC 上に残っているインストール情報（レジストリやランチャーの設定ファイル）だけからゲームを見つけます。
- **本体は小さくし、残りはプラグインにする。** 本体はライブラリ、フィルターセット、手動追加、標準のカード表示だけを持ちます。ストアへの対応、一覧の見せ方、IGDB との連携は、必要な人だけが[プラグイン](plugins.md)で追加します。
- **起動はできるだけ各ストアに任せる。** ストアの起動 URI（`steam://` など）を使い、アップデートやクラウドセーブ、DRM のチェックがいつもどおり動くようにします。
- **外部ライブラリに依存しない。** アプリ本体は NuGet パッケージを使わず、.NET 標準の機能と Windows API だけで実装しています。
- **データは PC の中だけに置く。** ライブラリは JSON ファイルに保存します。外部と通信するのは、カバー画像の取得、プラグインの追加、設定したときの IGDB だけです（[通信するとき](supported-apps.md#通信するとき)）。

## 対応プラットフォーム

| プラットフォーム | 自動検出 | 起動方法 | プレイ時間計測 |
| --- | --- | --- | --- |
| Steam | ○ | `steam://rungameid/<id>` | × |
| Epic Games | ○ | `com.epicgames.launcher://apps/...` | × |
| GOG | ○ | 実行ファイルを直接起動 | ○ |
| Ubisoft Connect | ○ | `uplay://launch/<id>/0` | × |
| Battle.net | ○ | 実行ファイルを直接起動 | △（[既知の制限](limitations.md)参照） |
| 手動追加 | — | 実行ファイル、ショートカット、または URI | 実行ファイルなら ○ |

手動追加以外は、プラグインを追加すると使えます。各プラットフォームの検出方法は [Scanners（ゲーム検出）](scanners.md) で説明します。

## 技術スタック

| 項目 | 内容 |
| --- | --- |
| 言語 | C# 14（Nullable 参照型有効） |
| ランタイム | .NET 10 LTS（`net10.0-windows`、サポート期限 2028/11/14） |
| UI | WPF |
| JSON | `System.Text.Json` |
| Windows 連携 | `Microsoft.Win32.Registry`、P/Invoke（`user32.dll`、`shell32.dll`、`dwmapi.dll`） |
| 外部パッケージ | なし（テストだけ xUnit を使用） |
| ドキュメント | DocFX 2.82.0（ローカルツール） |

## ビルドと実行

.NET 10 SDK が必要です。

```powershell
# 実行
dotnet run

# テスト
dotnet test tests/GameCont.Tests
```

## ディレクトリ構成

```text
GameCont/
├─ App.xaml / App.xaml.cs           アプリ全体のテーマ（色・スタイル）と例外処理
├─ MainWindow.xaml / .cs            メイン画面
├─ EditGameWindow.xaml / .cs        ゲームの追加・編集ダイアログ
├─ FilterSetEditorWindow.xaml / .cs フィルターセットの条件の編集
├─ TagManagerWindow.xaml / .cs      タグ管理
├─ TagPicker.xaml / .cs             タグを選ぶ部品
├─ CardView.xaml / .cs              標準のビュー（カード）
├─ PluginManagerWindow.xaml / .cs   プラグインの追加・更新・削除
├─ AboutWindow.xaml / .cs           バージョンの表示
├─ GameViewHost.cs                  ビューに渡すアプリの機能
├─ Models/                          アプリだけで使うデータ（フィルターセット、サイドバー、設定）
├─ Services/
│  ├─ LibraryService.cs             ライブラリの管理とスキャン結果の統合
│  ├─ LibraryStore.cs               JSON ファイルへの保存・読み込み
│  ├─ TagService.cs                 ライブラリ全体のタグ操作
│  ├─ GameLauncher.cs               ゲームの起動
│  └─ Plugins/                      プラグインの読み込み、ダウンロード、インストール
├─ PluginApi/                       アプリとプラグインの両方が使うライブラリ
│  ├─ IGameScanner.cs など          プラグインが実装するインターフェイス
│  ├─ CoverConverter.cs             カバー画像の読み込み
│  ├─ ScannerUtil.cs                ゲーム検出の補助処理
│  ├─ Models/                       ゲーム、タグ、プラットフォームのデータ
│  └─ Services/                     保存場所、アイコン、タイトルバー
├─ tests/                           単体テスト
├─ assets/                          アプリのアイコン（SVG から ICO を作る）
├─ installer/                       インストーラー（Inno Setup）
└─ docs/                            このドキュメント（DocFX）
```
