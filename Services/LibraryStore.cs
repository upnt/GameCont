using GameCont.Models;

namespace GameCont.Services;

/// <summary>ライブラリ、タグのルール、画面の設定を %AppData%\GameCont に JSON で保存する</summary>
public static class LibraryStore
{
    const string LibraryFile = "library.json";
    const string RulesFile = "tags.json";
    const string SettingsFile = "settings.json";

    public static List<Game> Load() => DataFile.Load<List<Game>>(LibraryFile) ?? [];

    public static void Save(IEnumerable<Game> games) => DataFile.Save(LibraryFile, games.ToList());

    public static TagRules LoadRules() => DataFile.Load<TagRules>(RulesFile) ?? new TagRules();

    public static void SaveRules(TagRules rules) => DataFile.Save(RulesFile, rules);

    /// <summary>画面の設定。まだ保存したことがなければ null</summary>
    public static AppSettings? LoadSettings() => DataFile.Load<AppSettings>(SettingsFile);

    public static void SaveSettings(AppSettings settings) => DataFile.Save(SettingsFile, settings);
}
