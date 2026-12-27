using GameCont.Models;

namespace GameCont.Plugins;

/// <summary>ストアなどから、インストール済みのゲームを見つけるプラグイン</summary>
public interface IGameScanner
{
    /// <summary>プラットフォーム名（「Steam」など）。見つけたゲームの <see cref="Game.Platform"/> にも同じ値を入れる</summary>
    string Platform { get; }

    /// <summary>プラットフォームの色（「#66C0F4」の形）。null なら名前から自動で決まる</summary>
    string? Color => null;

    /// <summary>
    /// インストール済みのゲームを検出する（バックグラウンドスレッドで呼ばれる）。
    /// ストアが入っていなければ空のリストを返す。一覧を読めなかったときは例外を出す（そのストアのゲームは削除されずに残る）。
    /// </summary>
    IReadOnlyList<Game> Scan();
}
