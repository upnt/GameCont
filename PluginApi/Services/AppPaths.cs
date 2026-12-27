namespace GameCont.Services;

/// <summary>データの保存場所</summary>
public static class AppPaths
{
    /// <summary>
    /// 通常は %AppData%\GameCont。開発中に普段のライブラリを触らずに試せるよう、
    /// 環境変数 GAMECONT_DATA_DIR で変えられる。
    /// </summary>
    public static string DataDirectory { get; } =
        Environment.GetEnvironmentVariable("GAMECONT_DATA_DIR") is { Length: > 0 } dir
            ? Path.GetFullPath(dir)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GameCont");
}
