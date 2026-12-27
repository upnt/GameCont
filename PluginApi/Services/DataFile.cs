using System.Text.Encodings.Web;
using System.Text.Json;

namespace GameCont.Services;

/// <summary><see cref="AppPaths.DataDirectory"/> の JSON ファイルを読み書きする</summary>
public static class DataFile
{
    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static bool Exists(string fileName) => File.Exists(PathOf(fileName));

    /// <summary>読み込む。無いか壊れていれば null（壊れたものは .broken を付けて残す）</summary>
    public static T? Load<T>(string fileName) where T : class
    {
        var path = PathOf(fileName);
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
        }
        catch
        {
            // 壊れたファイルは上書きされる前に退避しておく
            try { File.Copy(path, path + ".broken", overwrite: true); } catch { }
            return null;
        }
    }

    /// <summary>保存する。途中で失敗しても、前の内容は残る</summary>
    public static void Save<T>(string fileName, T value)
    {
        Directory.CreateDirectory(AppPaths.DataDirectory);
        var path = PathOf(fileName);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
        File.Move(tmp, path, overwrite: true);
    }

    static string PathOf(string fileName) => Path.Combine(AppPaths.DataDirectory, fileName);
}
