using System.Windows;
using GameCont.Models;
using GameCont.Plugins;

namespace GameCont;

/// <summary>画面に置いた絞り込みの部品（検索、フィルターセットなど）の集まり。1 つも無ければ、非表示以外のすべてのゲームを出す</summary>
/// <param name="games">ライブラリのゲーム</param>
/// <param name="allTags">ゲームに付いているすべてのタグ</param>
/// <param name="refresh">部品の条件が変わったときに、一覧を絞り込み直す</param>
/// <param name="failed">部品が例外を出したので外した。引数は理由</param>
public sealed class FilterList(Func<IReadOnlyList<Game>> games, Func<IReadOnlyList<Tag>> allTags, Action refresh, Action<string> failed)
{
    sealed record Entry(IGameFilter Plugin, IGameFilterControl Control);

    readonly HashSet<IGameFilter> _broken = [];
    IReadOnlyList<Entry> _entries = []; // 列挙中に外せるよう、変えるときは作り直す

    /// <summary>入っているプラグインに合わせて部品を足し引きする。残るものは、入力中の条件ごとそのまま使う</summary>
    public void Update(IReadOnlyCollection<IGameFilter> plugins)
    {
        foreach (var removed in _entries.Where(e => !plugins.Contains(e.Plugin)).ToList())
        {
            Run(removed, c => c.OnClosing());
            _entries = _entries.Where(e => e != removed).ToList();
        }

        var entries = new List<Entry>();
        foreach (var plugin in plugins.Where(p => !_broken.Contains(p)))
        {
            if (_entries.FirstOrDefault(e => e.Plugin == plugin) is { } current)
            {
                entries.Add(current);
                continue;
            }
            try { entries.Add(new Entry(plugin, plugin.Create(new Host(this, plugin)))); }
            catch (Exception ex) { failed(ex.Message); }
        }
        _entries = entries;
    }

    /// <summary>指定した場所に置く部品</summary>
    public IEnumerable<FrameworkElement> ViewsAt(FilterPlacement placement) =>
        Select(e => e.Plugin.Placement == placement ? e.Control.View : null).OfType<FrameworkElement>();

    public bool Matches(Game game) => Matches(game, except: null, showHidden: false);

    /// <summary>見出し。どの部品も出していなければ null</summary>
    public string? Title => Select(e => e.Control.Title).FirstOrDefault(t => t != null);

    public IEnumerable<IReadOnlyCollection<Tag>> SavedTags =>
        Select(e => e.Control.SavedTags.ToList()).SelectMany(sets => sets ?? []);

    public void OnLibraryChanged() => RunAll(c => c.OnLibraryChanged());
    public void OnFiltersChanged() => RunAll(c => c.OnFiltersChanged());
    public void OnAllGamesSelected() => RunAll(c => c.OnAllGamesSelected());
    public void OnClosing() => RunAll(c => c.OnClosing());

    bool Matches(Game game, IGameFilter? except, bool showHidden)
    {
        foreach (var entry in _entries.Where(e => e.Plugin != except))
        {
            try
            {
                if (!entry.Control.Matches(game)) return false;
                showHidden |= entry.Control.ShowsHidden;
            }
            catch (Exception ex)
            {
                Remove(entry, ex);
            }
        }
        return showHidden || !game.IsHidden;
    }

    void RunAll(Action<IGameFilterControl> action)
    {
        foreach (var entry in _entries) Run(entry, action);
    }

    void Run(Entry entry, Action<IGameFilterControl> action)
    {
        try { action(entry.Control); }
        catch (Exception ex) { Remove(entry, ex); }
    }

    IEnumerable<T?> Select<T>(Func<Entry, T?> get) where T : class
    {
        foreach (var entry in _entries)
        {
            T? value = null;
            try { value = get(entry); }
            catch (Exception ex) { Remove(entry, ex); }
            yield return value;
        }
    }

    /// <summary>例外を出した部品は、アプリを起動し直すまで外す（描画のたびに同じ失敗を繰り返さないように）</summary>
    void Remove(Entry entry, Exception ex)
    {
        if (!_broken.Add(entry.Plugin)) return;
        _entries = _entries.Where(e => e != entry).ToList();
        failed(ex.Message);
    }

    sealed class Host(FilterList owner, IGameFilter plugin) : IGameFilterHost
    {
        public IReadOnlyList<Game> Games => owner.Games;
        public IReadOnlyList<Tag> AllTags => owner.AllTags;

        public IReadOnlyList<Game> GetCandidates(bool showHidden) =>
            owner.Games.Where(g => owner.Matches(g, plugin, showHidden)).ToList();

        public IReadOnlyList<SaveConditionCommand> SaveCommands =>
            owner.Select(e => e.Plugin == plugin ? null : e.Control.SaveCommands).SelectMany(c => c ?? []).ToList();

        public void Refresh() => owner.Refresh();
    }

    IReadOnlyList<Game> Games => games();
    IReadOnlyList<Tag> AllTags => allTags();
    void Refresh() => refresh();
}
