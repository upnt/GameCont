using System.Windows;
using GameCont.Models;
using GameCont.Plugins;

namespace GameCont.Tests;

public class FilterListTests
{
    sealed class FakeFilter(Func<Game, bool>? matches = null, bool showsHidden = false, SaveConditionCommand? save = null) : IGameFilter, IGameFilterControl
    {
        public IGameFilterHost Host { get; private set; } = null!;
        public int Closed { get; private set; }
        public int Created { get; private set; }

        public FilterPlacement Placement => FilterPlacement.Bar;
        public IGameFilterControl Create(IGameFilterHost host)
        {
            Host = host;
            Created++;
            return this;
        }

        public FrameworkElement View => null!;
        public bool Matches(Game game) => matches?.Invoke(game) ?? true;
        public bool ShowsHidden => showsHidden;
        public IReadOnlyList<SaveConditionCommand> SaveCommands => save == null ? [] : [save];
        public void OnClosing() => Closed++;
    }

    static readonly Game A = new() { Name = "a" }, B = new() { Name = "b" }, Hidden = new() { Name = "h", IsHidden = true };
    readonly List<string> _errors = [];

    FilterList NewList(params IGameFilter[] filters)
    {
        var list = new FilterList(() => [A, B, Hidden], () => [], () => { }, _errors.Add);
        list.Update(filters);
        return list;
    }

    static string Shown(FilterList list) => string.Concat(new[] { A, B, Hidden }.Where(list.Matches).Select(g => g.Name));

    [Fact]
    public void Everything_but_hidden_games_is_shown_without_filters()
    {
        var list = NewList();
        Assert.Equal("ab", Shown(list));
        Assert.Null(list.Title);
        Assert.Empty(list.SavedTags);
    }

    [Fact]
    public void Games_must_match_every_filter() =>
        Assert.Equal("b", Shown(NewList(new FakeFilter(g => g != A), new FakeFilter(g => g != Hidden))));

    [Fact]
    public void One_filter_can_show_hidden_games() =>
        Assert.Equal("bh", Shown(NewList(new FakeFilter(g => g != A), new FakeFilter(showsHidden: true))));

    [Fact]
    public void Candidates_ignore_the_asking_filter()
    {
        var asking = new FakeFilter(_ => false);
        NewList(asking, new FakeFilter(g => g != A));
        Assert.Equal([B], asking.Host.GetCandidates(showHidden: false));
        Assert.Equal([B, Hidden], asking.Host.GetCandidates(showHidden: true));
    }

    [Fact]
    public void Save_commands_come_from_other_filters()
    {
        var save = new SaveConditionCommand("保存", "", true, _ => { });
        var (asking, saving) = (new FakeFilter(), new FakeFilter(save: save));
        NewList(asking, saving);
        Assert.Equal([save], asking.Host.SaveCommands);
        Assert.Empty(saving.Host.SaveCommands);
    }

    [Fact]
    public void Remaining_filters_are_kept_when_plugins_change()
    {
        var (kept, removed) = (new FakeFilter(), new FakeFilter(_ => false));
        var list = NewList(kept, removed);
        list.Update([kept]);
        Assert.Equal((1, 0, 1), (kept.Created, kept.Closed, removed.Closed));
        Assert.Equal("ab", Shown(list));
    }

    [Fact]
    public void Failing_filter_is_dropped_and_reported_once()
    {
        var broken = new FakeFilter(_ => throw new InvalidOperationException("x"));
        var list = NewList(broken, new FakeFilter(g => g != A));
        Assert.Equal("b", Shown(list));
        Assert.Equal(["x"], _errors);
        list.Update([broken]);
        Assert.Equal("ab", Shown(list));
    }
}
