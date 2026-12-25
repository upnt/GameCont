using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace GameCont.Models;

/// <summary>サイドバーの項目。「すべてのゲーム」、木、フィルターセット、または各階層の「その他」</summary>
public sealed class TreeItem : INotifyPropertyChanged
{
    bool _isSelected;

    TreeItem(string key, string label, string glyph)
    {
        Key = key;
        Label = label;
        Glyph = glyph;
    }

    public static TreeItem All(IEnumerable<Game> games) =>
        new("all", "すべてのゲーム", "▦") { Games = games.Where(g => !g.IsHidden).ToHashSet() };

    /// <summary>木そのものの項目。選ぶと「すべてのゲーム」と同じ一覧になり、そこから第 1 層を作れる</summary>
    public static TreeItem ForTree(FilterSet tree, IEnumerable<Game> games) =>
        new("node:" + tree.Id, tree.Name, "") { Node = tree, IsTree = true, Games = games.Where(g => !g.IsHidden).ToHashSet() };

    public static TreeItem ForNode(FilterSet node) => new("node:" + node.Id, node.Name, "◆") { Node = node };

    /// <summary>「その他」の項目。条件は持たないが、名前と子のフィルターセットを持てる</summary>
    public static TreeItem ForOther(FilterSet other) =>
        new("node:" + other.Id, other.Name, "…") { Node = other, IsOther = true };

    /// <summary>選択を保つための識別子</summary>
    public string Key { get; }
    public string Label { get; }
    public string Glyph { get; }

    /// <summary>フィルターセットまたは「その他」の項目なら、そのフィルターセット（「すべてのゲーム」なら null）</summary>
    public FilterSet? Node { get; private init; }

    public bool IsOther { get; private init; }

    public bool IsTree { get; private init; }

    /// <summary>この項目に当てはまるゲーム（子のフィルターセットのゲームも含む）</summary>
    public HashSet<Game> Games { get; private init; } = [];

    public List<TreeItem> Children { get; set; } = [];

    public int Count => Games.Count;

    public bool IsSelected
    {
        get => _isSelected;
        set { _isSelected = value; Notify(); }
    }

    public bool IsExpanded
    {
        get => Node?.IsExpanded ?? false;
        set
        {
            if (Node == null || Node.IsExpanded == value) return;
            Node.IsExpanded = value;
            Notify();
        }
    }

    public IEnumerable<TreeItem> SelfAndDescendants() => Children.SelectMany(c => c.SelfAndDescendants()).Prepend(this);

    public event PropertyChangedEventHandler? PropertyChanged;

    void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
