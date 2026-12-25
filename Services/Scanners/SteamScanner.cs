using GameCont.Models;
using Microsoft.Win32;

namespace GameCont.Services.Scanners;

public class SteamScanner : IGameScanner
{
    // Steamworks Common Redistributables など、ゲームではないアプリ
    static readonly HashSet<string> ExcludedAppIds = ["228980", "1070560", "1391110", "1628350"];
    static readonly string[] ExcludedNamePrefixes = ["Proton", "Steam Linux Runtime", "Steamworks", "SteamVR"];

    // カードに合う順。最後の 2 つは縦長
    static readonly string[] CoverPrefixes = ["header", "library_header", "library_hero", "library_capsule", "library_600x900"];

    public string Platform => PlatformInfo.Steam;

    public IReadOnlyList<Game> Scan()
    {
        var result = new List<Game>();
        var steamPath = FindSteamPath();
        if (steamPath == null) return result;

        var seen = new HashSet<string>();
        foreach (var library in GetLibraryFolders(steamPath))
        {
            var steamapps = Path.Combine(library, "steamapps");
            if (!Directory.Exists(steamapps)) continue;

            foreach (var manifest in Directory.EnumerateFiles(steamapps, "appmanifest_*.acf"))
            {
                Dictionary<string, string> kv;
                try { kv = ScannerUtil.ReadVdfPairs(File.ReadAllText(manifest)); }
                catch { continue; }

                if (!kv.TryGetValue("appid", out var appId) || !kv.TryGetValue("name", out var name)) continue;
                // appid は起動 URI に埋め込むため、数字以外を含むものは不正なマニフェストとして無視する
                if (appId.Length == 0 || !appId.All(char.IsAsciiDigit)) continue;
                if (ExcludedAppIds.Contains(appId)) continue;
                if (ExcludedNamePrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase))) continue;
                if (!seen.Add(appId)) continue;

                kv.TryGetValue("installdir", out var installDir);
                result.Add(new Game
                {
                    Id = "steam:" + appId,
                    Platform = Platform,
                    Name = name,
                    InstallPath = installDir != null ? Path.Combine(steamapps, "common", installDir) : null,
                    LaunchUri = $"steam://rungameid/{appId}",
                    CoverUrl = FindCover(steamPath, appId),
                });
            }
        }
        return result;
    }

    static string? FindSteamPath()
    {
        var path = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string
                   ?? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string;
        if (string.IsNullOrWhiteSpace(path)) return null;
        path = Path.GetFullPath(path.Replace('/', '\\'));
        return Directory.Exists(path) ? path : null;
    }

    static IEnumerable<string> GetLibraryFolders(string steamPath)
    {
        var folders = new List<string> { steamPath };
        var vdf = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
        {
            try
            {
                folders.AddRange(ScannerUtil.ReadVdfValues(File.ReadAllText(vdf), "path")
                    .Select(p => Path.GetFullPath(p.Replace('/', '\\'))));
            }
            catch
            {
                // ライブラリ設定が読めなくても既定ライブラリだけはスキャンする
            }
        }
        return folders.Distinct(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Steam がこの PC に保存した画像を探す。無ければ配信サーバーの URL を返す
    /// （新しいゲームは URL にハッシュが入るため、この URL では見つからないことがある）。
    /// </summary>
    static string FindCover(string steamPath, string appId)
    {
        var cache = Path.Combine(steamPath, "appcache", "librarycache");
        var legacy = Path.Combine(cache, $"{appId}_header.jpg");
        if (File.Exists(legacy)) return legacy;

        return FindCachedCover(Path.Combine(cache, appId))
               ?? $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/header.jpg";
    }

    /// <summary>
    /// ゲーム 1 本分のフォルダーから、カードに合う横長の画像を優先して選ぶ。
    /// 名前には「_japanese」のような言語が付くことがある。同じ種類が複数あれば新しいものを使う。
    /// </summary>
    public static string? FindCachedCover(string appDir)
    {
        try
        {
            if (!Directory.Exists(appDir)) return null;
            var files = new DirectoryInfo(appDir).EnumerateFiles("*.jpg", SearchOption.AllDirectories)
                .Where(f => !f.Name.StartsWith("library_hero_blur", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .ToList();
            return CoverPrefixes
                .Select(p => files.FirstOrDefault(f => f.Name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                .FirstOrDefault(f => f != null)?.FullName;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
