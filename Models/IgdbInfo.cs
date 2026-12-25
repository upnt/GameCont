namespace GameCont.Models;

/// <summary>IGDB から取得したゲームの情報</summary>
public class IgdbInfo
{
    /// <summary>照合した IGDB のゲーム ID。見つからなかった場合は null</summary>
    public long? GameId { get; set; }

    /// <summary>照合した IGDB のゲーム名（英語）</summary>
    public string? MatchedName { get; set; }

    /// <summary>ユーザーが候補から選んだか（再取得時に自動照合で上書きしない）</summary>
    public bool IsManualMatch { get; set; }

    public DateTime FetchedAt { get; set; } = DateTime.Now;

    /// <summary>自動照合したときの照合方式の版。古い版の結果は自動で照合し直す</summary>
    public int MatcherVersion { get; set; }

    /// <summary>最大プレイ人数（オンラインとローカルの大きいほう）。IGDB に情報がなければ null</summary>
    public int? MaxPlayers { get; set; }

    /// <summary>IGDB にある画像の URL。ストアの画像が無いゲームのカバーに使う</summary>
    public string? CoverUrl { get; set; }

    public List<Tag> Tags { get; set; } = [];
}
