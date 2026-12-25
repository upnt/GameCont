using System.Text.Json.Serialization;

namespace GameCont.Models;

/// <summary>
/// 保存したフィルターセットの木の集まり。「人数から始める」「ジャンルから始める」のように、切り口の違う木を並べて持てる。
/// 木そのものも <see cref="FilterSet"/> で表す（条件は持たず、すべてのゲームを対象にする）。子は親の結果をさらに絞り込む（親の条件 AND 自分の条件）。
/// 同じ階層のフィルターセットは互いに独立していて、1 本のゲームが複数に入ることがある。
/// どれにも当てはまらないゲームはその階層の「その他」に入り、「その他」も子のフィルターセットを持てる。
/// </summary>
public sealed class FilterForest
{
    public const string DefaultOtherName = "その他";

    /// <summary>木の一覧。<see cref="FilterSet.Children"/> が第 1 層、<see cref="FilterSet.Other"/> が第 1 層の「その他」</summary>
    public List<FilterSet> Trees { get; set; } = [];

    public static FilterSet NewOther() => new() { Name = DefaultOtherName };

    /// <summary>まだ使っていない「ツリー 1」のような名前</summary>
    public string NextTreeName() =>
        Enumerable.Range(1, Trees.Count + 1).Select(n => $"ツリー {n}").First(name => Trees.All(t => t.Name != name));

    // ---- 旧形式（木が 1 つだけで、その中身を直接持っていた）の読み込み用。書き出しはしない ----

    FilterSet LegacyTree
    {
        get
        {
            if (Trees.Count == 0) Trees.Add(new FilterSet { Name = NextTreeName() });
            return Trees[0];
        }
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<FilterSet>? Nodes
    {
        get => null;
        set { if (value is { Count: > 0 }) LegacyTree.Children = value; }
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FilterSet? Other
    {
        get => null;
        set { if (value != null) LegacyTree.Other = value; }
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OtherName
    {
        get => null;
        set { if (value != null && value != DefaultOtherName) LegacyTree.OtherBucket.Name = value; }
    }

    /// <summary>ゲームを絞り込み、サイドバー用の木を作る</summary>
    public List<TreeItem> Build(IReadOnlyCollection<Game> games) => Trees.Select(tree =>
    {
        var item = TreeItem.ForTree(tree, games);
        item.Children = BuildLevel(tree.Children, () => tree.OtherBucket, games, isRoot: true);
        return item;
    }).ToList();

    static List<TreeItem> BuildLevel(List<FilterSet> nodes, Func<FilterSet> other, IEnumerable<Game> candidates, bool isRoot)
    {
        // フィルターセットが 1 つもない階層には「その他」も作らない（すべてが親にそのまま残る）
        if (nodes.Count == 0) return [];

        var items = nodes.Select(TreeItem.ForNode).ToList();
        var otherItem = TreeItem.ForOther(other());

        foreach (var game in candidates)
        {
            // 非表示のゲームは、第 1 層では「非表示」を含めるフィルターセットにだけ入れる（「その他」にも入れない）。
            // 一度そのフィルターセットに入ったら、下の階層では普通のゲームとして扱う。
            var matched = false;
            foreach (var item in items.Where(i => isRoot ? i.Node!.Matches(game) : i.Node!.MatchesConditions(game)))
            {
                item.Games.Add(game);
                matched = true;
            }
            if (!matched && (!isRoot || !game.IsHidden)) otherItem.Games.Add(game);
        }

        foreach (var item in items.Append(otherItem))
        {
            var node = item.Node!;
            item.Children = BuildLevel(node.Children, () => node.OtherBucket, item.Games, isRoot: false);
        }

        items.Add(otherItem);
        return items;
    }

    /// <summary>「その他」を持っているフィルターセット（第 1 層なら木）を返す</summary>
    public FilterSet? OwnerOfOther(FilterSet other) => AllSets().FirstOrDefault(c => c.Other == other);

    /// <summary>親のフィルターセット（「その他」の場合もある。第 1 層なら木）を返す。木そのものなら null</summary>
    public FilterSet? ParentOf(FilterSet node) => AllSets().FirstOrDefault(c => c.Children.Contains(node));

    /// <summary>指定したフィルターセットが入っている一覧（親の Children、木そのものなら <see cref="Trees"/>）を返す</summary>
    public List<FilterSet>? ListContaining(FilterSet node) =>
        Trees.Contains(node) ? Trees : ParentOf(node)?.Children;

    /// <summary>すべての木と、そこに含まれるフィルターセットと「その他」（作成済みのもの）</summary>
    public IEnumerable<FilterSet> AllSets()
    {
        static IEnumerable<FilterSet> Walk(FilterSet c) =>
            c.Children.SelectMany(Walk).Concat(c.Other is { } o ? Walk(o) : []).Prepend(c);
        return Trees.SelectMany(Walk);
    }
}
