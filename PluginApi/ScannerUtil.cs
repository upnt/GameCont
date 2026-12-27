using System.Text.RegularExpressions;

namespace GameCont.Plugins;

/// <summary>ゲームを検出するときの補助処理</summary>
public static partial class ScannerUtil
{
    static readonly string[] ExcludedExeWords = ["unins", "crash", "setup", "redist", "vcredist", "dxsetup", "report", "helper", "install"];

    /// <summary>"C:\foo\bar.exe",0 のようなアイコン指定から実ファイルパスを取り出す</summary>
    public static string? ParseIconPath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var s = value.Trim();
        var comma = s.LastIndexOf(',');
        if (comma > 0 && int.TryParse(s[(comma + 1)..].Trim(), out _)) s = s[..comma];
        s = s.Trim().Trim('"');
        return File.Exists(s) ? s : null;
    }

    /// <summary>インストールフォルダからメインの実行ファイルらしきものを推測する（最大サイズの exe）</summary>
    public static string? GuessMainExecutable(string? dir)
    {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
        try
        {
            var candidates = Directory.EnumerateFiles(dir, "*.exe")
                .Concat(Directory.EnumerateDirectories(dir).SelectMany(d =>
                {
                    try { return Directory.EnumerateFiles(d, "*.exe"); }
                    catch { return []; }
                }));
            return candidates
                .Where(f => !ExcludedExeWords.Any(w => Path.GetFileName(f).Contains(w, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(f => new FileInfo(f).Length)
                .FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Valve の KeyValues (VDF/ACF) から "key" "value" の組を取り出す（先に出たものを優先）</summary>
    public static Dictionary<string, string> ReadVdfPairs(string text)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in VdfPairRegex().Matches(text))
            result.TryAdd(m.Groups["k"].Value, UnescapeVdf(m.Groups["v"].Value));
        return result;
    }

    public static IEnumerable<string> ReadVdfValues(string text, string key) =>
        VdfPairRegex().Matches(text)
            .Where(m => string.Equals(m.Groups["k"].Value, key, StringComparison.OrdinalIgnoreCase))
            .Select(m => UnescapeVdf(m.Groups["v"].Value));

    static string UnescapeVdf(string s) => s.Replace("\\\\", "\\").Replace("\\\"", "\"");

    [GeneratedRegex("\"(?<k>[^\"]+)\"\\s+\"(?<v>(?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex VdfPairRegex();
}
