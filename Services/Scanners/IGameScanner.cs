using GameCont.Models;

namespace GameCont.Services.Scanners;

public interface IGameScanner
{
    string Platform { get; }

    /// <summary>インストール済みのゲームを検出する（バックグラウンドスレッドで呼ばれる）</summary>
    IReadOnlyList<Game> Scan();
}
