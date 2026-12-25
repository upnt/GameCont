using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using GameCont.Models;
using GameCont.Services;

namespace GameCont;

public partial class FilterSetEditorWindow : Window
{
    readonly FilterSet? _filterSet;
    readonly Func<FilterSet, IReadOnlyList<Game>> _preview;
    readonly List<Tag> _allTags;
    readonly LibraryService _library;
    readonly GroupVM _root;
    ConditionRow? _pickingRow;
    List<TagPickerItem> _pickerItems = [];

    /// <summary>保存されたフィルターセット（新規作成時は新しいインスタンス）</summary>
    public FilterSet? Result { get; private set; }

    /// <param name="filterSet">編集するフィルターセット。新規なら null</param>
    /// <param name="preview">条件を渡すと、このフィルターセットに当てはまるゲームを返す（親の絞り込みを考慮済み）</param>
    /// <param name="draft">新規作成時の初期値（絞り込みから保存するときなど）</param>
    /// <param name="note">画面上部の案内（配置先の説明など）</param>
    public FilterSetEditorWindow(FilterSet? filterSet, LibraryService library, Func<FilterSet, IReadOnlyList<Game>> preview,
        FilterSet? draft, string note)
    {
        _filterSet = filterSet;
        _library = library;
        _preview = preview;
        _allTags = library.AllTags().Union(library.ConditionTags()).ToList();

        InitializeComponent();
        WindowTheme.UseDarkTitleBar(this);
        MaxHeight = SystemParameters.WorkArea.Height - 40;
        Picker.Hint = "クリックで追加 / 削除します。数字はそのタグを持つゲームの本数です。新しい名前を入力するか、種類の見出しの ＋ を押すと、新しいタグを作成できます。";
        Picker.AllowCreate = true;
        Picker.ItemInvoked += Picker_ItemInvoked;
        Picker.CreateRequested += Picker_CreateRequested;

        var source = filterSet ?? draft;
        Title = HeaderText.Text = filterSet != null ? "フィルターセットを編集" : "フィルターセットを作成";
        NameBox.Text = source?.Name ?? "";
        NoteText.Text = note;

        _root = GroupVM.From(source?.Conditions ?? [], source?.MatchAll ?? true, depth: 1);
        if (_root.Items.Count == 0) _root.Add(new ConditionRow([]));
        _root.Changed += UpdatePreview;
        RootGroupHost.Content = _root;

        UpdatePreview();
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    FilterSet BuildFilterSet() => new()
    {
        Id = _filterSet?.Id ?? Guid.NewGuid().ToString("N"),
        Name = NameBox.Text.Trim(),
        MatchAll = _root.MatchAll,
        Conditions = _root.ToConditions(),
    };

    void UpdatePreview()
    {
        var draft = BuildFilterSet();
        SummaryText.Text = draft.Describe();
        if (draft.Conditions.Count == 0)
        {
            PreviewCount.Text = "タグを選ぶと、当てはまるゲームがここに表示されます。";
            PreviewNames.Text = "";
            return;
        }
        var matched = _preview(draft).Select(g => g.DisplayName)
            .OrderBy(n => n, StringComparer.CurrentCulture).ToList();
        PreviewCount.Text = $"当てはまるゲーム: {matched.Count} 本";
        PreviewNames.Text = matched.Count == 0
            ? "条件を見直してください。"
            : string.Join("、", matched.Take(8)) + (matched.Count > 8 ? $" ほか {matched.Count - 8} 本" : "");
    }

    void OpenPicker(ConditionRow row, UIElement anchor)
    {
        _pickingRow = row;
        LoadPickerItems(row);
        Picker.FocusSearch();
        PickerPopup.PlacementTarget = anchor;
        PickerPopup.IsOpen = true;
    }

    void LoadPickerItems(ConditionRow row)
    {
        _pickerItems = _allTags
            .Select(tag => new TagPickerItem(tag)
            {
                Count = _library.Games.Count(g => g.GetTags().Contains(tag)),
                State = row.Tags.Contains(tag) ? TagPickState.Included : TagPickState.None,
            })
            .OrderBy(i => i.Tag.Kind)
            .ThenByDescending(i => i.Count)
            .ThenBy(i => i.Tag.Name, StringComparer.CurrentCulture)
            .ToList();
        Picker.SetItems(_pickerItems);
    }

    /// <summary>まだどのゲームにも付いていないタグを作り、条件に足す（ゲームには後から付けられる）</summary>
    void Picker_CreateRequested(Tag created)
    {
        if (_pickingRow == null) return;
        var tag = _library.Rules.Resolve(created);
        if (!_allTags.Contains(tag)) _allTags.Add(tag);
        if (!_pickingRow.Tags.Contains(tag)) _pickingRow.Tags.Add(tag);
        LoadPickerItems(_pickingRow);
    }

    void Picker_ItemInvoked(TagPickerItem item, bool secondary)
    {
        if (_pickingRow == null) return;
        if (_pickingRow.Tags.Remove(item.Tag))
        {
            item.State = TagPickState.None;
        }
        else
        {
            _pickingRow.Tags.Add(item.Tag);
            item.State = TagPickState.Included;
        }
    }

    static GroupVM? GroupOf(object sender) => (sender as FrameworkElement)?.DataContext as GroupVM;

    void AddCondition_Click(object sender, RoutedEventArgs e) => GroupOf(sender)?.Add(new ConditionRow([]));

    void AddGroup_Click(object sender, RoutedEventArgs e)
    {
        if (GroupOf(sender) is not { CanAddGroup: true } group) return;
        var child = new GroupVM(group.Depth + 1);
        child.Add(new ConditionRow([]));
        group.Add(child);
    }

    void RemoveItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is FilterItemVM { Parent: { } parent } item) parent.Remove(item);
    }

    void AddTags_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ConditionRow row } button) OpenPicker(row, button);
    }

    void RemoveTag_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Tag tag, Tag: ConditionRow row }) row.Tags.Remove(tag);
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        var draft = BuildFilterSet();
        if (draft.Name.Length == 0)
        {
            Warn("名前を入力してください。");
            return;
        }
        if (draft.Conditions.Count == 0)
        {
            Warn("タグを 1 つ以上選んでください。");
            return;
        }

        if (_filterSet != null)
        {
            // 子のフィルターセット・「その他」・開閉状態はそのまま残す
            _filterSet.Name = draft.Name;
            _filterSet.MatchAll = draft.MatchAll;
            _filterSet.Conditions = draft.Conditions;
            Result = _filterSet;
        }
        else
        {
            Result = draft;
        }
        DialogResult = true;
    }

    void Warn(string message) =>
        MessageBox.Show(this, message, "GameCont", MessageBoxButton.OK, MessageBoxImage.Warning);
}

/// <summary>条件画面の 1 項目（条件またはグループ）</summary>
public abstract class FilterItemVM : INotifyPropertyChanged
{
    string _prefix = "";

    public GroupVM? Parent { get; set; }

    /// <summary>行の頭に出す「かつ」「または」（グループの先頭の項目は空）</summary>
    public string Prefix
    {
        get => _prefix;
        set { _prefix = value; Notify(); }
    }

    /// <summary>中身が変わった（プレビューの更新用）</summary>
    public event Action? Changed;

    protected void RaiseChanged() => Changed?.Invoke();

    public abstract FilterCondition ToCondition();

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>条件の 1 行（複数のタグと、その組み合わせ方）</summary>
public sealed class ConditionRow : FilterItemVM
{
    int _operatorIndex;

    public ConditionRow(IEnumerable<Tag> tags)
    {
        Tags = new ObservableCollection<Tag>(tags);
        Tags.CollectionChanged += (_, _) => RaiseChanged();
    }

    public ObservableCollection<Tag> Tags { get; }

    /// <summary><see cref="ConditionOperator"/> の値（0: いずれか / 1: すべて / 2: どれも含まない）</summary>
    public int OperatorIndex
    {
        get => _operatorIndex;
        set { _operatorIndex = value; Notify(); RaiseChanged(); }
    }

    public override FilterCondition ToCondition() =>
        new() { Tags = Tags.ToList(), Operator = (ConditionOperator)OperatorIndex };
}

/// <summary>グループ（中は「すべて」か「いずれか」の 1 種類だけで組み合わせる）</summary>
public sealed class GroupVM(int depth) : FilterItemVM
{
    int _matchIndex;

    public int Depth { get; } = depth;

    /// <summary>フィルターセットの条件全体（いちばん外側）か</summary>
    public bool IsRoot => Depth == 1;

    public bool CanAddGroup => Depth < FilterCondition.MaxDepth;

    public ObservableCollection<FilterItemVM> Items { get; } = [];

    /// <summary>0: すべて（かつ） / 1: いずれか（または）</summary>
    public int MatchIndex
    {
        get => _matchIndex;
        set { _matchIndex = value; Notify(); UpdatePrefixes(); RaiseChanged(); }
    }

    public bool MatchAll => MatchIndex == 0;

    public static GroupVM From(IEnumerable<FilterCondition> conditions, bool matchAll, int depth)
    {
        var group = new GroupVM(depth) { _matchIndex = matchAll ? 0 : 1 };
        foreach (var c in conditions)
        {
            group.Add(c.IsGroup
                ? From(c.Items!, !c.MatchAny, depth + 1)
                : new ConditionRow(c.Tags) { OperatorIndex = (int)c.Operator });
        }
        return group;
    }

    public void Add(FilterItemVM item)
    {
        item.Parent = this;
        item.Changed += RaiseChanged;
        Items.Add(item);
        UpdatePrefixes();
        RaiseChanged();
    }

    public void Remove(FilterItemVM item)
    {
        item.Changed -= RaiseChanged;
        Items.Remove(item);
        UpdatePrefixes();
        RaiseChanged();
    }

    void UpdatePrefixes()
    {
        for (var i = 0; i < Items.Count; i++)
            Items[i].Prefix = i == 0 ? "" : MatchAll ? "かつ" : "または";
    }

    /// <summary>空の条件・空のグループを除いた条件の並び</summary>
    public List<FilterCondition> ToConditions() =>
        Items.Select(i => i.ToCondition()).Where(c => !c.IsEmpty).ToList();

    public override FilterCondition ToCondition() => new() { Items = ToConditions(), MatchAny = !MatchAll };
}
