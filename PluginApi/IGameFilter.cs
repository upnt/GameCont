using System.Windows;
using GameCont.Models;

namespace GameCont.Plugins;

/// <summary>検索や絞り込みのように、画面に部品を足して、表示するゲームを選ぶプラグイン</summary>
public interface IGameFilter
{
    /// <summary>部品を置く場所</summary>
    FilterPlacement Placement { get; }

    /// <summary>部品を作る。アプリの起動かプラグインの追加のときに 1 回呼ばれる</summary>
    IGameFilterControl Create(IGameFilterHost host);
}

/// <summary><see cref="IGameFilter"/> の部品を置く場所</summary>
public enum FilterPlacement
{
    /// <summary>左側の「すべてのゲーム」の下</summary>
    Sidebar,

    /// <summary>見出しの行の右端</summary>
    Header,

    /// <summary>見出しと一覧の間</summary>
    Bar,
}

/// <summary>
/// 画面に置いた絞り込みの部品。一覧に出るのは、すべての部品の <see cref="Matches"/> を満たすゲーム。
/// 条件が変わったら <see cref="IGameFilterHost.Refresh"/> を呼ぶ。どのメンバーも UI スレッドから呼ばれる。
/// </summary>
public interface IGameFilterControl
{
    /// <summary>画面に置く部品</summary>
    FrameworkElement View { get; }

    /// <summary>今の条件にゲームが当てはまるか。何も絞り込んでいなければ true</summary>
    bool Matches(Game game);

    /// <summary>今の条件が、非表示のゲームも対象にしているか。どの部品も false なら、非表示のゲームは出ない</summary>
    bool ShowsHidden => false;

    /// <summary>「すべてのゲーム」の代わりに見出しに出す文字。出さないなら null</summary>
    string? Title => null;

    /// <summary>ほかの部品の条件に、名前を付けて保存できる操作。ほかの部品がボタンにして出す</summary>
    IReadOnlyList<SaveConditionCommand> SaveCommands => [];

    /// <summary>保存してある条件ごとの、使っているタグ。タグ管理とタグの候補に出す</summary>
    IEnumerable<IReadOnlyCollection<Tag>> SavedTags => [];

    /// <summary>
    /// ゲームかタグが変わった。タグの名前が変わったときもここで知らせるので、
    /// 保存している条件のタグは <see cref="TagRules.Resolve"/> で新しい名前にそろえる。
    /// </summary>
    void OnLibraryChanged() { }

    /// <summary>どれかの部品の条件か、ゲームが変わって、一覧を絞り込み直した</summary>
    void OnFiltersChanged() { }

    /// <summary>「すべてのゲーム」が選ばれた。<see cref="Title"/> を出しているなら、その選択を外す</summary>
    void OnAllGamesSelected() { }

    /// <summary>アプリを終わるか、プラグインが削除された</summary>
    void OnClosing() { }
}

/// <summary>条件に名前を付けて保存する操作</summary>
/// <param name="Label">ボタンの文字</param>
/// <param name="Description">ボタンの説明</param>
/// <param name="IsPrimary">目立たせるか</param>
/// <param name="Execute">保存を始める（名前を尋ねる画面などを出す）</param>
public sealed record SaveConditionCommand(string Label, string Description, bool IsPrimary, Action<SaveConditionRequest> Execute);

/// <summary>保存してほしい条件</summary>
/// <param name="Name">名前の候補</param>
/// <param name="Conditions">条件。すべてを満たすゲームが当てはまる</param>
/// <param name="Anchor">押されたボタン（メニューを出す位置に使う）</param>
/// <param name="Saved">保存できたときに呼ぶ。取りやめたときは呼ばない</param>
public sealed record SaveConditionRequest(string Name, IReadOnlyList<FilterCondition> Conditions, FrameworkElement Anchor, Action Saved);

/// <summary>絞り込みの部品から使えるアプリの機能</summary>
public interface IGameFilterHost
{
    /// <summary>ライブラリのすべてのゲーム（非表示のものも含む）</summary>
    IReadOnlyList<Game> Games { get; }

    /// <summary>ライブラリのゲームに付いているすべてのタグ（種類、名前の順）</summary>
    IReadOnlyList<Tag> AllTags { get; }

    /// <summary>ほかの部品の条件をすべて満たすゲーム。「選ぶと何本残るか」を数えるのに使う</summary>
    /// <param name="showHidden">この部品が非表示のゲームも対象にする（<see cref="IGameFilterControl.ShowsHidden"/>）としたときの結果にするか</param>
    IReadOnlyList<Game> GetCandidates(bool showHidden);

    /// <summary>ほかの部品が持つ、条件を保存する操作。無ければ空</summary>
    IReadOnlyList<SaveConditionCommand> SaveCommands { get; }

    /// <summary>条件が変わったので、一覧を絞り込み直す</summary>
    void Refresh();
}
