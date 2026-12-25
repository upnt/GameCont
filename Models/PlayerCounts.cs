using System.Text;
using System.Text.RegularExpressions;

namespace GameCont.Models;

/// <summary>
/// 遊べる人数の書式。「1, 4」（1 人か 4 人）、「2-4」（2〜4 人）、「8+」（8 人以上）と、その組み合わせ。
/// 範囲の上限が <see cref="int.MaxValue"/> なら「以上」を表す。
/// </summary>
public static partial class PlayerCounts
{
    /// <summary>
    /// 入力を読み取る。全角、「1人か4人」「2〜4人」「8人以上」「1 or 4」のような書き方も受け付ける。
    /// 空欄や読み取れないものは null。
    /// </summary>
    public static List<(int Min, int Max)>? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var s = text.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        s = s.Replace("人", "").Replace("以上", "+").Replace("から", "-").Replace("or", ",");
        s = Regex.Replace(s, @"\s*[-~〜ー–—−]+\s*", "-");
        s = Regex.Replace(s, @"\s+\+", "+");

        var ranges = new List<(int Min, int Max)>();
        foreach (var part in Regex.Split(s, @"[\s,、・/か]+").Where(p => p.Length > 0))
        {
            var m = PartRegex().Match(part);
            if (!m.Success || !int.TryParse(m.Groups["min"].Value, out var min) || min < 1) return null;
            var max = min;
            if (m.Groups["plus"].Success) max = int.MaxValue;
            else if (m.Groups["max"].Success && (!int.TryParse(m.Groups["max"].Value, out max) || max < min)) return null;
            ranges.Add((min, max));
        }
        return ranges.Count > 0 ? ranges : null;
    }

    /// <summary>「1, 2-4, 8+」の形にそろえる</summary>
    public static string Format(IEnumerable<(int Min, int Max)> ranges) =>
        string.Join(", ", ranges.OrderBy(r => r.Min).Distinct()
            .Select(r => r.Max == int.MaxValue ? $"{r.Min}+" : r.Max == r.Min ? $"{r.Min}" : $"{r.Min}-{r.Max}"));

    [GeneratedRegex(@"^(?<min>[0-9]+)(?:(?<plus>\+)|-(?<max>[0-9]+))?$")]
    private static partial Regex PartRegex();
}
