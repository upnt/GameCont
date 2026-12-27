namespace GameCont.Plugins;

/// <summary>
/// プラグインとアプリの約束（この PluginApi アセンブリの公開メンバー）の番号。
/// プラグインは、ビルドしたときの <see cref="Version"/> を plugin.json の apiVersion に書く。
/// </summary>
public static class PluginApiInfo
{
    /// <summary>今の番号。公開メンバーを足したり変えたりしたら上げる</summary>
    public const int Version = 1;

    /// <summary>読み込める最も古い番号。古いプラグインが動かなくなる変更をしたら、<see cref="Version"/> に合わせる</summary>
    public const int MinVersion = 1;
}
