using System.Windows.Media;

namespace GameCont.Models;

public static class PlatformInfo
{
    public const string Other = "その他";

    // プラグインを外したあとに残ったゲームや、手動で追加したゲームも同じ色にするため、よく使う名前はここで持つ
    static readonly Dictionary<string, string> Colors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Steam"] = "#66C0F4",
        ["Epic Games"] = "#D9D9D9",
        ["GOG"] = "#B57BFF",
        ["Ubisoft Connect"] = "#F2A33A",
        ["Battle.net"] = "#3D7BFF",
        ["Xbox"] = "#5DC21E",
        ["EA"] = "#FF5A5A",
        ["Amazon"] = "#FF9900",
        [Other] = "#9AA4B2",
    };

    static readonly string[] Palette = ["#4FD1C5", "#F687B3", "#F6E05E", "#68D391", "#FC8181", "#90CDF4", "#D6BCFA"];

    static readonly Dictionary<string, SolidColorBrush> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>プラットフォームの色を登録する（<see cref="Plugins.IGameScanner.Color"/> の値）</summary>
    public static void SetColor(string platform, string color)
    {
        Colors[platform] = color;
        Cache.Remove(platform);
    }

    public static SolidColorBrush GetBrush(string platform)
    {
        if (Cache.TryGetValue(platform, out var brush)) return brush;

        brush = new SolidColorBrush(Parse(Colors.GetValueOrDefault(platform)) ?? Parse(Palette[(uint)StableHash(platform) % Palette.Length])!.Value);
        brush.Freeze();
        Cache[platform] = brush;
        return brush;
    }

    static Color? Parse(string? color)
    {
        if (color == null) return null;
        try { return (Color)ColorConverter.ConvertFromString(color); }
        catch (FormatException) { return null; } // プラグインが書き間違えた色は使わない
    }

    static int StableHash(string s)
    {
        unchecked
        {
            var h = 17;
            foreach (var c in s) h = h * 31 + c;
            return h;
        }
    }
}
