using System.Text.Json;
using GameCont.Models;
using Microsoft.Win32;

namespace GameCont.Services.Scanners;

public class EpicScanner : IGameScanner
{
    public string Platform => PlatformInfo.Epic;

    public IReadOnlyList<Game> Scan()
    {
        var result = new List<Game>();
        var manifests = FindManifestDirectory();
        if (!Directory.Exists(manifests)) return result;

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
                });
            }
            catch
            {
                // 壊れたマニフェストは無視
            }
        }
        return result;
    }

    static string FindManifestDirectory()
    {
        var dataPath = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Epic Games\EpicGamesLauncher", "AppDataPath", null) as string;
        return !string.IsNullOrWhiteSpace(dataPath)
            ? Path.Combine(dataPath, "Manifests")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
    }

    static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
