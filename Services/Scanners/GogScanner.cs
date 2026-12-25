using GameCont.Models;
using Microsoft.Win32;

namespace GameCont.Services.Scanners;

public class GogScanner : IGameScanner
{
    public string Platform => PlatformInfo.Gog;

    public IReadOnlyList<Game> Scan()
    {
        var result = new List<Game>();
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using var games = hklm.OpenSubKey(@"SOFTWARE\GOG.com\Games");
        if (games == null) return result;

        foreach (var sub in games.GetSubKeyNames())
        {
            using var key = games.OpenSubKey(sub);
            if (key == null) continue;

            var name = key.GetValue("gameName") as string;
            var exe = key.GetValue("exe") as string;
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(exe)) continue;
            // DLC は dependsOn に本体のIDが入る
            if (!string.IsNullOrWhiteSpace(key.GetValue("dependsOn") as string)) continue;

            var id = key.GetValue("gameID") as string ?? sub;
            result.Add(new Game
            {
                Id = "gog:" + id,
                Platform = Platform,
                Name = name,
                InstallPath = key.GetValue("path") as string,
                ExecutablePath = exe,
                Arguments = key.GetValue("launchParam") as string,
                WorkingDirectory = key.GetValue("workingDir") as string,
            });
        }
        return result;
    }
}
