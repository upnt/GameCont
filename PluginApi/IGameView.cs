using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using GameCont.Models;

namespace GameCont.Plugins;

/// <summary>ゲーム一覧の見せ方（ビュー）を追加するプラグイン</summary>
public interface IGameView
{
    /// <summary>プラグインの中で一意な ID。選んだビューを覚えておくのに使う</summary>
    string Id { get; }

    /// <summary>切り替えボタンの説明に出す名前</summary>
    string Name { get; }

    /// <summary>切り替えボタンに出す 1 文字の記号</summary>
    string Glyph { get; }

    /// <summary>
    /// 画面を作る。ビューに切り替えるたびに呼ばれる。
    /// ゲームを表す要素は DataContext を <see cref="Game"/> にしておく。そうすると、
    /// ダブルクリックでの起動と右クリックのメニューはアプリ側で動く。
    /// </summary>
    FrameworkElement Create(IGameViewHost host);
}

/// <summary>ビューから使えるアプリの機能</summary>
public interface IGameViewHost
{
    /// <summary>
    /// 表示するゲーム（<see cref="Game"/>）。検索と絞り込みはアプリ側で済んでいる。
    /// 並べ替えは SortDescriptions を変えてよい（ビューを切り替えると名前順に戻る）。
    /// </summary>
    ICollectionView Games { get; }

    /// <summary>ゲームを起動する。CommandParameter に <see cref="Game"/> を渡す</summary>
    ICommand LaunchCommand { get; }

    /// <summary>お気に入りを切り替える。CommandParameter に <see cref="Game"/> を渡す</summary>
    ICommand ToggleFavoriteCommand { get; }

    /// <summary>このビューが保存した設定を読む。無ければ null</summary>
    string? GetSetting(string key);

    /// <summary>このビューの設定を保存する（次に起動したときも残る）</summary>
    void SetSetting(string key, string value);
}
