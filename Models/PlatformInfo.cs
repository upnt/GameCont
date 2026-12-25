using System.Windows.Media;

namespace GameCont.Models;

public static class PlatformInfo
{
    public const string Steam = "Steam";
    public const string Epic = "Epic Games";
    public const string Gog = "GOG";
    public const string Ubisoft = "Ubisoft Connect";
    public const string BattleNet = "Battle.net";
    public const string Other = "その他";

    static readonly string[] Order = [Steam, Epic, Gog, Ubisoft, BattleNet];

    static readonly Dictionary<string, string> KnownColors = new(StringComparer.OrdinalIgnoreCase)
    {
        [Steam] = "#66C0F4",
        [Epic] = "#D9D9D9",
        [Gog] = "#B57BFF",
        [Ubisoft] = "#F2A33A",
        [BattleNet] = "#3D7BFF",
        ["Xbox"] = "#5DC21E",
        ["EA"] = "#FF5A5A",
        ["Amazon"] = "#FF9900",
        [Other] = "#9AA4B2",
    };

    static readonly string[] Palette = ["#4FD1C5", "#F687B3", "#F6E05E", "#68D391", "#FC8181", "#90CDF4", "#D6BCFA"];

    static readonly Dictionary<string, SolidColorBrush> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static SolidColorBrush GetBrush(string platform)
    {
        if (Cache.TryGetValue(platform, out var brush)) return brush;

        var hex = KnownColors.TryGetValue(platform, out var known)
            ? known
            : Palette[(uint)StableHash(platform) % Palette.Length];
        brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        Cache[platform] = brush;
        return brush;
    }

    /// <summary>主要ランチャーを先頭、「その他」を末尾にして並べる</summary>
    public static IEnumerable<string> Ordered(IEnumerable<string> platforms) =>
        platforms.Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(p =>
            {
                if (string.Equals(p, Other, StringComparison.OrdinalIgnoreCase)) return int.MaxValue;
                var i = Array.FindIndex(Order, o => string.Equals(o, p, StringComparison.OrdinalIgnoreCase));
                return i < 0 ? 1000 : i;
            })
            .ThenBy(p => p, StringComparer.CurrentCulture);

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
