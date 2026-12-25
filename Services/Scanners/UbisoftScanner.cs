using GameCont.Models;
using Microsoft.Win32;

namespace GameCont.Services.Scanners;

public class UbisoftScanner : IGameScanner
{
    public string Platform => PlatformInfo.Ubisoft;

    public IReadOnlyList<Game> Scan()
    {
        var result = new List<Game>();
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using var installs = hklm.OpenSubKey(@"SOFTWARE\Ubisoft\Launcher\Installs");
        if (installs == null) return result;

        foreach (var id in installs.GetSubKeyNames())
        {
            // ID は起動 URI に埋め込むため、数字以外を含むものは無視する
            if (id.Length == 0 || !id.All(char.IsAsciiDigit)) continue;
            using var key = installs.OpenSubKey(id);
            var dir = key?.GetValue("InstallDir") as string;
            if (string.IsNullOrWhiteSpace(dir)) continue;
            dir = Path.GetFullPath(dir.Replace('/', '\\')).TrimEnd('\\');
            if (!Directory.Exists(dir)) continue;

            result.Add(new Game
            {
                Id = "ubisoft:" + id,
                Platform = Platform,
                Name = Path.GetFileName(dir),
                InstallPath = dir,
                LaunchUri = $"uplay://launch/{id}/0",
                IconPath = ScannerUtil.GuessMainExecutable(dir),
            });
        }
        return result;
    }
}
