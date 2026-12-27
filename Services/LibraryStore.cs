using System.Text.Encodings.Web;
using System.Text.Json;
using GameCont.Models;

namespace GameCont.Services;

/// <summary>ライブラリとフィルターセットを %AppData%\GameCont に JSON で保存する</summary>
public static class LibraryStore
{
    static string DataDirectory => AppPaths.DataDirectory;

    const string LibraryFile = "library.json";
    const string ForestFile = "filters.json";
    const string RulesFile = "tags.json";
    const string SettingsFile = "settings.json";

    /// <summary>排他的に振り分けていた頃の木（1 つだけ）。移行のために読むだけ</summary>
    const string LegacyTreeFile = "classification.json";

    /// <summary>木構造にする前のコレクション（平らな一覧）。移行のために読むだけ</summary>
    const string LegacyCollectionsFile = "collections.json";

    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static List<Game> Load() => LoadList<Game>(LibraryFile);

    public static void Save(IEnumerable<Game> games) => Save(LibraryFile, games.ToList());

    /// <summary>フィルターセットの木をすべて読む。まだ無ければ、以前の分類の木やコレクションを引き継ぐ</summary>
    public static FilterForest LoadForest()
    {
        foreach (var file in new[] { ForestFile, LegacyTreeFile })
            if (File.Exists(Path.Combine(DataDirectory, file)))
                return Load<FilterForest>(file) ?? new FilterForest();
        return new FilterForest { Nodes = LoadList<FilterSet>(LegacyCollectionsFile) };
    }

    public static void SaveForest(FilterForest forest) => Save(ForestFile, forest);

    public static TagRules LoadRules() => Load<TagRules>(RulesFile) ?? new TagRules();

    public static void SaveRules(TagRules rules) => Save(RulesFile, rules);

    /// <summary>画面の設定。まだ保存したことがなければ null</summary>
    public static AppSettings? LoadSettings() => Load<AppSettings>(SettingsFile);

    public static void SaveSettings(AppSettings settings) => Save(SettingsFile, settings);

    static List<T> LoadList<T>(string fileName) => Load<List<T>>(fileName) ?? [];

    static T? Load<T>(string fileName) where T : class
    {
        var path = Path.Combine(DataDirectory, fileName);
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

    static void Save<T>(string fileName, T value)
    {
        Directory.CreateDirectory(DataDirectory);
        var path = Path.Combine(DataDirectory, fileName);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
        File.Move(tmp, path, overwrite: true);
    }
}
