using System.Text.Json;
using GameCont.Models;
using Microsoft.Win32;

namespace GameCont.Services.Scanners;

public class EpicScanner : IGameScanner
{
    // カードに合う横長の画像を優先する。最後の 2 つは縦長
    static readonly string[] CoverTypes = ["DieselGameBox", "OfferImageWide", "DieselStoreFrontWide", "DieselGameBoxTall", "OfferImageTall"];

    public string Platform => PlatformInfo.Epic;

    public IReadOnlyList<Game> Scan()
    {
        var result = new List<Game>();
        var data = FindDataDirectory();
        var manifests = Path.Combine(data, "Manifests");
        if (!Directory.Exists(manifests)) return result;
        var covers = ReadCovers(Path.Combine(data, "Catalog", "catcache.bin"));

        foreach (var file in Directory.EnumerateFiles(manifests, "*.item"))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                var root = doc.RootElement;

                var appName = Str(root, "AppName");
                var displayName = Str(root, "DisplayName");
                if (appName == null || displayName == null) continue;

                // DLC は本体と同じ MainGameAppName を持たない
                var mainApp = Str(root, "MainGameAppName");
                if (!string.IsNullOrEmpty(mainApp) && mainApp != appName) continue;
                if (root.TryGetProperty("bIsIncompleteInstall", out var incomplete) && incomplete.ValueKind == JsonValueKind.True) continue;
                if (root.TryGetProperty("AppCategories", out var categories) && categories.ValueKind == JsonValueKind.Array
                    && !categories.EnumerateArray().Any(c => c.GetString() == "games")) continue;

                var installLocation = Str(root, "InstallLocation");
                var launchExe = Str(root, "LaunchExecutable");
                var ns = Str(root, "CatalogNamespace");
                var itemId = Str(root, "CatalogItemId");
                // マニフェストのフォルダーは一般ユーザーも書き込めることがあるため、URI に入れる値はエスケープする
                var launchId = ns != null && itemId != null
                    ? $"{Uri.EscapeDataString(ns)}%3A{Uri.EscapeDataString(itemId)}%3A{Uri.EscapeDataString(appName)}"
                    : Uri.EscapeDataString(appName);

                result.Add(new Game
                {
                    Id = "epic:" + appName,
                    Platform = Platform,
                    Name = displayName,
                    InstallPath = installLocation,
                    LaunchUri = $"com.epicgames.launcher://apps/{launchId}?action=launch&silent=true",
                    IconPath = installLocation != null && launchExe != null ? Path.Combine(installLocation, launchExe) : null,
                    CoverUrl = itemId != null ? covers.GetValueOrDefault(itemId) : null,
                });
            }
            catch
            {
                // 壊れたマニフェストは無視
            }
        }
        return result;
    }

    /// <summary>
    /// ランチャーが保存しているカタログ（Base64 の JSON）から、アイテム ID ごとの画像の URL を取り出す。
    /// 公開された仕様ではないので、読めなければ画像なしとして扱う。
    /// </summary>
    public static Dictionary<string, string> ReadCovers(string catalogFile)
    {
        var covers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(catalogFile)) return covers;
            using var doc = JsonDocument.Parse(Convert.FromBase64String(File.ReadAllText(catalogFile)));
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (Str(item, "id") is not { } id
                    || !item.TryGetProperty("keyImages", out var images) || images.ValueKind != JsonValueKind.Array) continue;

                var urls = images.EnumerateArray()
                    .Select(i => (Type: Str(i, "type"), Url: Str(i, "url")))
                    .Where(i => i.Url != null && i.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                var url = CoverTypes.Select(t => urls.FirstOrDefault(i => i.Type == t).Url).FirstOrDefault(u => u != null);
                if (url != null) covers[id] = Shrink(url);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException
                                       or JsonException or InvalidOperationException)
        {
            // 途中まで読めた分だけ使う
        }
        return covers;
    }

    /// <summary>元の画像は 1 枚 2MB ほどあるため、Epic の画像サーバーに縮小したものを頼む</summary>
    static string Shrink(string url) =>
        url.StartsWith("https://cdn1.epicgames.com/", StringComparison.OrdinalIgnoreCase) && !url.Contains('?')
            ? url + "?w=640&h=360&resize=1"
            : url;

    static string FindDataDirectory()
    {
        var dataPath = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Epic Games\EpicGamesLauncher", "AppDataPath", null) as string;
        return !string.IsNullOrWhiteSpace(dataPath)
            ? dataPath
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data");
    }

    static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
