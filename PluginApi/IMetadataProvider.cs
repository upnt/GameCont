using System.Windows;
using GameCont.Models;

namespace GameCont.Plugins;

/// <summary>タグや画像などの、ゲームの情報を取得するプラグイン。有効になるのは最初に見つかった 1 つだけ</summary>
public interface IMetadataProvider
{
    /// <summary>情報の提供元の名前（「IGDB」など）</summary>
    string Name { get; }

    /// <summary>認証情報などの準備ができていて、取得できる状態か</summary>
    bool IsConfigured { get; }

    /// <summary>
    /// まだ取得していないゲームの情報を取得し、<see cref="Game.Igdb"/> に入れる。UI スレッドから呼ばれる。
    /// 戻り値は取得できたゲームの数。
    /// </summary>
    Task<int> FetchAsync(IReadOnlyList<Game> games, IProgress<string> progress, CancellationToken ct = default);

    /// <summary>候補から選び直す画面を出す。選ばなかったら null</summary>
    IgdbInfo? ChooseMatch(Window owner, string gameName);
}

/// <summary>設定画面を持つプラグインが、ほかのインターフェイスと一緒に実装する</summary>
public interface IPluginSettings
{
    /// <summary>設定画面を開き、閉じるまで待つ</summary>
    void ShowSettings(Window owner);
}
