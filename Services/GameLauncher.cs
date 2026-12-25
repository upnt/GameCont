using System.Diagnostics;
using GameCont.Models;

namespace GameCont.Services;

public static class GameLauncher
{
    /// <summary>
    /// ゲームを起動する。実行ファイルを直接起動した場合はプレイ時間計測用にプロセスを返す。
    /// URI 経由（ランチャー任せ）の場合は null。
    /// </summary>
    public static Process? Launch(Game game)
    {
        if (!string.IsNullOrWhiteSpace(game.LaunchUri))
        {
            var uri = game.LaunchUri.Trim();
            var psi = uri.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
                ? new ProcessStartInfo("explorer.exe", uri)
                : new ProcessStartInfo(uri);
            psi.UseShellExecute = true;
            Process.Start(psi)?.Dispose();
            return null;
        }

        if (!string.IsNullOrWhiteSpace(game.ExecutablePath))
        {
            var exe = game.ExecutablePath.Trim('"');
            if (!File.Exists(exe)) throw new FileNotFoundException($"実行ファイルが見つかりません:\n{exe}");

            return Process.Start(new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Arguments = game.Arguments ?? "",
                WorkingDirectory = Directory.Exists(game.WorkingDirectory)
                    ? game.WorkingDirectory
                    : Path.GetDirectoryName(exe) ?? "",
            });
        }

        throw new InvalidOperationException("起動方法（実行ファイルまたは起動URI）が設定されていません。");
    }
}
