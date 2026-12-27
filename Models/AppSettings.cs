namespace GameCont.Models;

/// <summary>画面の設定（settings.json）</summary>
public sealed class AppSettings
{
    /// <summary>最後に起動した版の、画面の構成の番号。以前の版から更新したかを見分ける</summary>
    public int Layout { get; set; }

    /// <summary>選んでいるビューのキー（「プラグインの ID/ビューの ID」）。空なら最初のビュー</summary>
    public string View { get; set; } = "";

    /// <summary>ビューごとの設定。キーは「ビューのキー:設定の名前」</summary>
    public Dictionary<string, string> ViewSettings { get; set; } = [];
}
