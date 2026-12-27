using System.Collections.ObjectModel;
using GameCont.Models;
using GameCont.Services.Plugins;

namespace GameCont.Services;

public record ScanResult(int Found, int Added, int Removed, IReadOnlyList<string> Errors);

public class LibraryService(PluginManager plugins)
{
    public ObservableCollection<Game> Games { get; } = [];

    /// <summary>プラグインが保存している条件ごとの、使っているタグ</summary>
    public Func<IEnumerable<IReadOnlyCollection<Tag>>> SavedTags { get; set; } = () => [];

    /// <summary>タグの名前の変更・統合と、すべてのゲームから外したタグ</summary>
    public TagRules Rules => TagRules.Current;

    public void Load()
    {
        TagRules.Current = LibraryStore.LoadRules(); // ゲームのタグ計算で使うので最初に読む
        foreach (var game in LibraryStore.Load())
            Games.Add(game);
    }

    public void Save() => LibraryStore.Save(Games);

    public void SaveRules() => LibraryStore.SaveRules(Rules);

    public void SaveAll()
    {
        Save();
        SaveRules();
    }

    /// <summary>ライブラリ内のゲームに付いているすべてのタグ（種類→名前の順）</summary>
    public List<Tag> AllTags() =>
        Games.SelectMany(g => g.GetTags())
            .Append(TagInfo.Favorite)
            .Append(TagInfo.Hidden)
            .Distinct()
            .OrderBy(t => t.Kind)
            .ThenBy(t => t.Name, StringComparer.CurrentCulture)
            .ToList();

    /// <summary>保存した条件に使われているタグ（まだどのゲームにも付いていないものを含む）</summary>
    public IEnumerable<Tag> ConditionTags() => SavedTags().SelectMany(tags => tags).Where(t => !Rules.IsHidden(t)).Distinct();

    /// <summary>このタグを使っている、保存した条件の数</summary>
    public int CountConditions(Tag tag) => SavedTags().Count(tags => tags.Contains(tag));

    public void Add(Game game)
    {
        Games.Add(game);
        Save();
    }

    public void Remove(Game game)
    {
        Games.Remove(game);
        Save();
    }

    /// <summary>このゲームを見つけたプラグインが今もあり、削除しても次のスキャンで戻ってくるか</summary>
    public bool IsScanned(Game game) =>
        !game.IsManual && plugins.Scanners.Any(s => string.Equals(s.Platform, game.Platform, StringComparison.OrdinalIgnoreCase));

    /// <summary>ストアのプラグインをすべて実行してライブラリと統合する。UIスレッドから呼ぶこと。</summary>
    public async Task<ScanResult> ScanAsync()
    {
        var scanners = plugins.Scanners.ToList();
        var (found, succeeded, errors) = await Task.Run(() =>
        {
            var found = new List<Game>();
            var succeeded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var errors = new List<string>();
            foreach (var scanner in scanners)
            {
                try
                {
                    found.AddRange(scanner.Scan());
                    succeeded.Add(scanner.Platform);
                }
                catch (Exception ex)
                {
                    errors.Add($"{scanner.Platform}: {ex.Message}");
                }
            }
            return (found, succeeded, errors);
        });

        var existing = new Dictionary<string, Game>();
        foreach (var game in Games) existing.TryAdd(game.Id, game);

        var foundIds = new HashSet<string>();
        var added = 0;
        foreach (var game in found)
        {
            if (!foundIds.Add(game.Id)) continue;
            if (existing.TryGetValue(game.Id, out var current))
            {
                current.UpdateFrom(game);
            }
            else
            {
                Games.Add(game);
                added++;
            }
        }

        // アンインストールされたゲームを除去（スキャンに失敗したストアと、プラグインの無いストアのゲームは残す）
        var stale = Games
            .Where(g => !g.IsManual && succeeded.Contains(g.Platform) && !foundIds.Contains(g.Id))
            .ToList();
        foreach (var game in stale) Games.Remove(game);

        Save();
        return new ScanResult(foundIds.Count, added, stale.Count, errors);
    }
}
