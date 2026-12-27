namespace GameCont.Models;

/// <summary>画面の設定（settings.json）</summary>
public sealed class AppSettings
{
    /// <summary>選んでいるビューのキー（「プラグインの ID/ビューの ID」）。空なら標準のカード</summary>
    public string View { get; set; } = "";

    /// <summary>ビューごとの設定。キーは「ビューのキー:設定の名前」</summary>
    public Dictionary<string, string> ViewSettings { get; set; } = [];
}
