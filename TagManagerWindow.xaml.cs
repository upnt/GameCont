using System.Globalization;
using System.Windows;
using System.Windows.Data;
using GameCont.Models;
using GameCont.Services;

namespace GameCont;

/// <summary>ライブラリ全体のタグを管理する画面（名前変更・統合・削除・元に戻す）</summary>
public partial class TagManagerWindow : Window
{
    static readonly CompareInfo Japanese = CultureInfo.GetCultureInfo("ja-JP").CompareInfo;
    const CompareOptions LooseMatch = CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;

    readonly LibraryService _library;
    ListCollectionView? _view;
    Tag? _selectedTag;

    readonly Action _changed;

    /// <param name="changed">変更して保存するたびに呼ぶ</param>
    public TagManagerWindow(LibraryService library, Action changed)
    {
        _changed = changed;
        _library = library;
        InitializeComponent();
        WindowTheme.UseDarkTitleBar(this);
        Reload();
    }

    void Reload()
    {
        var rows = _library.AllTags()
            .Select(tag => new TagRowVM(tag,
                _library.Games.Count(g => g.GetTags().Contains(tag)),
                TagService.SourceOf(_library, tag) switch
                {
                    TagService.Source.Basic => "基本",
                    TagService.Source.Imported => "IGDB",
                    _ => "自分で追加",
                }))
            .ToList();
        _view = new ListCollectionView(rows);
        _view.GroupDescriptions.Add(new PropertyGroupDescription($"{nameof(TagRowVM.Tag)}.{nameof(Models.Tag.KindLabel)}"));
        _view.Filter = o => MatchesSearch(((TagRowVM)o).Tag);
        TagList.ItemsSource = _view;

        HiddenList.ItemsSource = _library.Rules.Hidden.ToList();
        NoHiddenText.Visibility = _library.Rules.Hidden.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        AliasList.ItemsSource = _library.Rules.Aliases.ToList();
        NoAliasText.Visibility = _library.Rules.Aliases.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        TagList.SelectedItem = rows.FirstOrDefault(r => r.Tag == _selectedTag);
        ShowDetail(TagList.SelectedItem as TagRowVM);
    }

    bool MatchesSearch(Tag tag)
    {
        var query = SearchBox.Text.Trim();
        return query.Length == 0
               || Japanese.IndexOf(tag.Name, query, LooseMatch) >= 0
               || Japanese.IndexOf(tag.KindLabel, query, LooseMatch) >= 0;
    }

    void ShowDetail(TagRowVM? row)
    {
        _selectedTag = row?.Tag;
        RenameButton.IsEnabled = DeleteButton.IsEnabled = row != null && !TagInfo.IsDerived(row.Tag.Kind);
        if (row == null)
        {
            DetailKind.Text = "";
            DetailName.Text = "タグを選んでください";
            DetailInfo.Text = "左の一覧からタグを選ぶと、名前の変更・統合や、すべてのゲームから外す操作ができます。";
            DetailGames.Text = "";
            return;
        }

        var games = _library.Games.Where(g => g.GetTags().Contains(row.Tag)).Select(g => g.DisplayName)
            .OrderBy(n => n, StringComparer.CurrentCulture).ToList();
        var usage = _library.CountConditions(row.Tag);
        DetailKind.Text = row.Tag.KindLabel;
        DetailName.Text = row.Tag.Name;
        DetailInfo.Text = row.SourceLabel switch
        {
            "基本" => "ゲームの情報（プラットフォーム・状態・プレイ人数）から自動で付くタグです。ここでは変更できません。",
            "IGDB" => "IGDB から取り込んだタグです。外したり名前を変えたりしても、取り直したときに同じ変更が効きます。",
            _ => "自分で足したタグです。",
        } + (usage > 0 ? $"\n{usage} 個の保存した条件で使われています（名前を変えると条件も書き換わります）。" : "");
        DetailGames.Text = $"付いているゲーム: {games.Count} 本"
                           + (games.Count > 0 ? "\n" + string.Join("、", games.Take(10)) + (games.Count > 10 ? $" ほか {games.Count - 10} 本" : "") : "");
    }

    void Commit()
    {
        _library.SaveAll();
        _changed(); // プラグインが条件のタグを書き換えてから、使っている数を出し直す
        Reload();
    }

    void SearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => _view?.Refresh();

    void TagList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) =>
        ShowDetail(TagList.SelectedItem as TagRowVM);

    void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedTag is not { } tag) return;
        var dialog = new RenameTagWindow(tag, _library.AllTags()) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is not { } target || target == tag) return;
        TagService.Rename(_library, tag, target);
        _selectedTag = target;
        Commit();
    }

    void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedTag is not { } tag) return;
        var usage = _library.CountConditions(tag);
        var message = $"「{tag.Display}」をすべてのゲームから外しますか？"
                      + (TagService.SourceOf(_library, tag) == TagService.Source.Imported
                          ? "\nIGDB から取り直しても付きません（この画面からいつでも戻せます）。"
                          : "\n自分で足したタグなので、すべてのゲームから消えます。")
                      + (usage > 0 ? $"\n\n{usage} 個の保存した条件で使われています。条件はそのまま残りますが、このタグには当てはまらなくなります。" : "");
        if (MessageBox.Show(this, message, "GameCont", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        TagService.Delete(_library, tag);
        _selectedTag = null;
        Commit();
    }

    void RestoreHidden_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not Tag tag) return;
        TagService.Restore(_library, tag);
        _selectedTag = tag;
        Commit();
    }

    void RemoveAlias_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not TagAlias alias) return;
        var answer = MessageBox.Show(this,
            $"「{alias.From.Display} → {alias.To.Display}」のルールを解除しますか？\n自動で付くタグは元の名前に戻ります（自分で足したタグや保存した条件は、今の名前のままです）。",
            "GameCont", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        TagService.RemoveAlias(_library, alias);
        Commit();
    }
}

/// <summary>タグ管理の一覧の 1 行</summary>
public sealed class TagRowVM(Tag tag, int count, string sourceLabel)
{
    public Tag Tag { get; } = tag;
    public int Count { get; } = count;
    public string SourceLabel { get; } = sourceLabel;
}
