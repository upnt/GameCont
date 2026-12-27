using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using GameCont.Models;

namespace GameCont;

/// <summary>タグを検索しながら選ぶパネル。ゲームの編集画面と、絞り込みやフィルターセットのプラグインで使う</summary>
public partial class TagPicker : UserControl
{
    static readonly CompareInfo Japanese = CultureInfo.GetCultureInfo("ja-JP").CompareInfo;
    const CompareOptions LooseMatch = CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;

    ListCollectionView? _view;
    IReadOnlyList<TagPickerItem> _items = [];

    /// <summary>タグがクリックされた（isSecondary は右クリック）</summary>
    public event Action<TagPickerItem, bool>? ItemInvoked;

    /// <summary>新しいタグを作るよう求められた（<see cref="AllowCreate"/> のときだけ）</summary>
    public event Action<Tag>? CreateRequested;

    /// <summary>新しいタグを作る行やボタンを出すか</summary>
    public bool AllowCreate { get; set; }

    public TagPicker()
    {
        InitializeComponent();
    }

    public string Hint
    {
        get => HintText.Text;
        set => HintText.Text = value;
    }

    public void SetItems(IReadOnlyList<TagPickerItem> items)
    {
        _items = items;
        _view = new ListCollectionView(items.ToList());
        _view.GroupDescriptions.Add(new PropertyGroupDescription($"{nameof(TagPickerItem.Tag)}.{nameof(Models.Tag.KindLabel)}"));
        _view.Filter = o => MatchesSearch((TagPickerItem)o);
        TagList.ItemsSource = _view;
        UpdateEmpty();
    }

    public void FocusSearch()
    {
        SearchBox.Clear();
        Dispatcher.BeginInvoke(() => Keyboard.Focus(SearchBox), System.Windows.Threading.DispatcherPriority.Input);
        Scroller.ScrollToTop();
    }

    bool MatchesSearch(TagPickerItem item)
    {
        var query = SearchBox.Text.Trim();
        // ひらがな/カタカナ、全角/半角、大文字/小文字の違いを無視して探す
        return query.Length == 0
               || Japanese.IndexOf(item.Tag.Name, query, LooseMatch) >= 0
               || Japanese.IndexOf(item.Tag.KindLabel, query, LooseMatch) >= 0;
    }

    void UpdateEmpty()
    {
        var query = SearchBox.Text.Trim();
        var canCreate = AllowCreate && query.Length > 0 && FindByName(query) == null;
        CreateText.Text = $"「{query}」をマイタグとして作成";
        CreateRow.Visibility = canCreate ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Visibility = _view is { IsEmpty: true } && !canCreate ? Visibility.Visible : Visibility.Collapsed;

        // 名前を入力したら、マイタグ以外の種類でも作れるようにする。同じ名前のタグが既にある種類は除く
        var kinds = AllowCreate && query.Length > 0
            ? TagInfo.EditableKinds
                .Where(k => !(canCreate && k == TagKind.Manual) && FindByName(query, k) == null)
                .Select(k => new KindChoice(k, TagInfo.KindLabel(k))).ToList()
            : [];
        KindList.ItemsSource = kinds;
        KindPanel.Visibility = kinds.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    sealed record KindChoice(TagKind Kind, string Label);

    TagPickerItem? FindByName(string name, TagKind? kind = null) =>
        _items.FirstOrDefault(i => (kind == null || i.Tag.Kind == kind) && Japanese.Compare(i.Tag.Name, name, LooseMatch) == 0);

    void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _view?.Refresh();
        UpdateEmpty();
    }

    /// <summary>Enter: 作成できるなら作成、候補が 1 つだけならそれを選ぶ</summary>
    void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        var query = SearchBox.Text.Trim();
        if (CreateRow.Visibility == Visibility.Visible)
        {
            RequestCreate();
            return;
        }
        var visible = _view?.Cast<TagPickerItem>().ToList() ?? [];
        var exact = FindByName(query);
        if ((exact ?? (visible.Count == 1 ? visible[0] : null)) is { } target) ItemInvoked?.Invoke(target, false);
    }

    void CreateRow_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => RequestCreate();

    void RequestCreate()
    {
        var name = SearchBox.Text.Trim();
        if (name.Length > 0) Create(new Tag(TagKind.Manual, name));
    }

    /// <summary>種類と名前を尋ねて作る。入力画面を開くとパネル（Popup）は閉じる</summary>
    void CreateWithDialog(TagKind kind)
    {
        var dialog = new NewTagWindow(kind, SearchBox.Text.Trim()) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true && dialog.Result is { } tag) Create(tag);
    }

    void Create(Tag tag)
    {
        // 同じ種類・同じ名前のタグが既にあれば、重複して作らずにそれを選ぶ
        if (FindByName(tag.Name, tag.Kind) is not { } existing) CreateRequested?.Invoke(tag);
        else if (existing.State == TagPickState.None) ItemInvoked?.Invoke(existing, false);
        SearchBox.Clear();
    }

    void CreateWithKind_Click(object sender, RoutedEventArgs e)
    {
        var name = SearchBox.Text.Trim();
        if (name.Length > 0 && (sender as FrameworkElement)?.DataContext is KindChoice choice) Create(new Tag(choice.Kind, name));
    }

    /// <summary>種類の見出し（グループの名前）から、作成できる種類を求める</summary>
    static TagKind? EditableKindOf(object sender) =>
        (sender as FrameworkElement)?.DataContext is CollectionViewGroup group
            ? TagInfo.EditableKinds.Cast<TagKind?>().FirstOrDefault(k => TagInfo.KindLabel(k!.Value).Equals(group.Name))
            : null;

    void GroupCreate_Loaded(object sender, RoutedEventArgs e) =>
        ((UIElement)sender).Visibility = AllowCreate && EditableKindOf(sender) != null ? Visibility.Visible : Visibility.Collapsed;

    void GroupCreate_Click(object sender, RoutedEventArgs e)
    {
        if (EditableKindOf(sender) is { } kind) CreateWithDialog(kind);
    }

    void Row_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is TagPickerItem item) ItemInvoked?.Invoke(item, false);
    }

    void Row_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is TagPickerItem item) ItemInvoked?.Invoke(item, true);
        e.Handled = true;
    }
}

public enum TagPickState
{
    None,
    Included,
    Excluded,
}

/// <summary>パネルの 1 行（タグ、件数、選択状態）</summary>
public class TagPickerItem(Tag tag) : INotifyPropertyChanged
{
    static readonly Brush IncludedBrush = Frozen("#4ADE80");
    static readonly Brush ExcludedBrush = Frozen("#F87171");

    int _count;
    TagPickState _state;

    public Tag Tag { get; } = tag;

    public int Count
    {
        get => _count;
        set { _count = value; Notify(); Notify(nameof(IsDimmed)); }
    }

    public TagPickState State
    {
        get => _state;
        set { _state = value; Notify(); Notify(nameof(StateGlyph)); Notify(nameof(StateBrush)); Notify(nameof(IsDimmed)); }
    }

    public string StateGlyph => State switch { TagPickState.Included => "✓", TagPickState.Excluded => "−", _ => "" };

    public Brush StateBrush => State == TagPickState.Excluded ? ExcludedBrush : IncludedBrush;

    /// <summary>選んでも 1 本も残らないタグは薄く表示する</summary>
    public bool IsDimmed => Count == 0 && State == TagPickState.None;

    public event PropertyChangedEventHandler? PropertyChanged;

    void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
