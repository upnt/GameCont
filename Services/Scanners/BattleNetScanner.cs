using GameCont.Models;
using Microsoft.Win32;

namespace GameCont.Services.Scanners;

/// <summary>Blizzard のゲームはアンインストール情報から検出する</summary>
public class BattleNetScanner : IGameScanner
{
    const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public string Platform => PlatformInfo.BattleNet;

    public IReadOnlyList<Game> Scan()
    {
        var result = new List<Game>();
        var seen = new HashSet<string>();

        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var uninstall = hklm.OpenSubKey(UninstallKey);
            if (uninstall == null) continue;

            foreach (var sub in uninstall.GetSubKeyNames())
            {
                using var key = uninstall.OpenSubKey(sub);
                if (key == null) continue;
                if (!string.Equals(key.GetValue("Publisher") as string, "Blizzard Entertainment", StringComparison.OrdinalIgnoreCase)) continue;

                var name = key.GetValue("DisplayName") as string;
                if (string.IsNullOrWhiteSpace(name) || name.Equals("Battle.net", StringComparison.OrdinalIgnoreCase)) continue;
                if (!seen.Add(sub)) continue;

                var installDir = key.GetValue("InstallLocation") as string;
                // 起動するのはアンインストール情報に明記された実行ファイルだけ（推測した exe は実行しない）
                var exe = ScannerUtil.ParseIconPath(key.GetValue("DisplayIcon") as string);
                if (exe == null) continue;

                result.Add(new Game
                {
                    Id = "battlenet:" + sub,
                    Platform = Platform,
                    Name = name,
                    InstallPath = installDir,
                    ExecutablePath = exe,
                });
            }
        }
        return result;
    }
}
