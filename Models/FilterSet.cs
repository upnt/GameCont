using System.Text.Json.Serialization;

namespace GameCont.Models;

/// <summary>
/// 名前を付けて保存した、タグの絞り込み条件（木構造の 1 ノード）。
/// 子のフィルターセットは、このフィルターセットの結果をさらに絞り込む。
/// </summary>
public class FilterSet
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";

    /// <summary>子のフィルターセット（並び順は表示だけに使う）</summary>
    public List<FilterSet> Children { get; set; } = [];

    /// <summary>
    /// 子のフィルターセットのどれにも当てはまらないゲームを入れる「その他」。条件は持たないが、名前と子のフィルターセットを持てる。
    /// 必要になるまで作らない（作らないと JSON にも書き出さない）。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FilterSet? Other { get; set; }

    /// <summary>「その他」（無ければ作る）</summary>
    [JsonIgnore]
    public FilterSet OtherBucket => Other ??= FilterForest.NewOther();

    /// <summary>旧形式（「その他」の名前だけを持っていた）の読み込み用。書き出しはしない</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OtherName
    {
        get => null;
        set { if (value != null && value != FilterForest.DefaultOtherName) OtherBucket.Name = value; }
    }

    /// <summary>サイドバーで子を開いているか</summary>
    public bool IsExpanded { get; set; } = true;

    /// <summary>true: すべての条件に一致（AND） / false: いずれかの条件に一致（OR）</summary>
    public bool MatchAll { get; set; } = true;

    /// <summary>条件。<see cref="FilterCondition.Items"/> を持つものはグループ（入れ子の条件）</summary>
    public List<FilterCondition> Conditions { get; set; } = [];

    /// <summary>「非表示」タグを含める条件があるか（あれば非表示のゲームも対象にする）</summary>
    [JsonIgnore]
    public bool IncludesHidden => Conditions.Any(c => c.IncludesTag(TagInfo.Hidden));

    public bool Matches(Game game) => (!game.IsHidden || IncludesHidden) && MatchesConditions(game);

    /// <summary>非表示の扱いを除いた、条件だけの判定</summary>
    public bool MatchesConditions(Game game) =>
        FilterCondition.MatchesAll(Conditions, MatchAll, game.GetTags().ToHashSet()) ?? false;

    /// <summary>「（ノベル か ストーリー重視 を含む）かつ ホラー を含む」のような、条件を読み下した文章</summary>
    public string Describe() => FilterCondition.DescribeAll(Conditions, MatchAll, nested: false);

    /// <summary>
    /// このフィルターセットの条件に、さらに条件を AND で足したもの（同じ階層に保存するときに使う）。
    /// 元が「すべて」ならそのまま足し、「いずれか」なら元の条件をグループで包んでから足す。
    /// </summary>
    public List<FilterCondition> ConditionsAndAlso(IEnumerable<FilterCondition> extra)
    {
        var own = Conditions.Where(c => !c.IsEmpty).Select(c => c.Clone()).ToList();
        if (!MatchAll && own.Count > 1)
            own = [new FilterCondition { Items = own, MatchAny = true }];
        return [.. own, .. extra.Select(c => c.Clone())];
    }
}

[JsonConverter(typeof(JsonStringEnumConverter<ConditionOperator>))]
public enum ConditionOperator
{
    /// <summary>いずれかを含む</summary>
    Any,

    /// <summary>すべてを含む</summary>
    All,

    /// <summary>どれも含まない</summary>
    None,
}

/// <summary>
/// 1 つの条件（複数のタグとその組み合わせ方）、またはグループ（中に条件やグループを持つ）。
/// グループの中は「すべて」か「いずれか」の 1 種類だけで組み合わせる（読みやすさのため、AND と OR を混ぜない）。
/// </summary>
public class FilterCondition
{
    /// <summary>画面で作れる入れ子の深さ（フィルターセットの条件全体を 1 段目と数える）</summary>
    public const int MaxDepth = 3;

    public List<Tag> Tags { get; set; } = [];

    public ConditionOperator Operator { get; set; }

    /// <summary>グループなら、その中の条件。条件なら null</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<FilterCondition>? Items { get; set; }

    /// <summary>グループの中を「いずれか（OR）」で組み合わせるか（false なら「すべて（AND）」）</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool MatchAny { get; set; }

    [JsonIgnore]
    public bool IsGroup => Items != null;

    /// <summary>タグが 1 つも選ばれていない（グループなら中身がすべて空）</summary>
    [JsonIgnore]
    public bool IsEmpty => IsGroup ? Items!.All(i => i.IsEmpty) : Tags.Count == 0;

    public bool Matches(IReadOnlySet<Tag> gameTags) =>
        IsGroup
            ? MatchesAll(Items!, !MatchAny, gameTags) ?? true
            : Operator switch
            {
                ConditionOperator.All => Tags.All(gameTags.Contains),
                ConditionOperator.None => !Tags.Any(gameTags.Contains),
                _ => Tags.Any(gameTags.Contains),
            };

    /// <summary>条件の並びを AND / OR で判定する。空でない条件が 1 つもなければ null</summary>
    public static bool? MatchesAll(IEnumerable<FilterCondition> conditions, bool matchAll, IReadOnlySet<Tag> gameTags)
    {
        var active = conditions.Where(c => !c.IsEmpty).ToList();
        if (active.Count == 0) return null;
        return matchAll ? active.All(c => c.Matches(gameTags)) : active.Any(c => c.Matches(gameTags));
    }

    /// <summary>このタグを「含める」形で使っているか（含まない、では数えない）</summary>
    public bool IncludesTag(Tag tag) =>
        IsGroup ? Items!.Any(i => i.IncludesTag(tag)) : Operator != ConditionOperator.None && Tags.Contains(tag);

    public FilterCondition Clone() => new()
    {
        Tags = Tags.ToList(),
        Operator = Operator,
        MatchAny = MatchAny,
        Items = Items?.Select(i => i.Clone()).ToList(),
    };

    public string Describe()
    {
        if (IsGroup) return DescribeAll(Items!, !MatchAny, nested: true);
        var names = Tags.Select(t => t.Name).ToList();
        return Operator switch
        {
            _ when names.Count == 1 => names[0] + (Operator == ConditionOperator.None ? " を含まない" : " を含む"),
            ConditionOperator.All => string.Join(" と ", names) + " をすべて含む",
            ConditionOperator.None => string.Join(" も ", names) + " も含まない",
            _ => string.Join(" か ", names) + " を含む",
        };
    }

    public static string DescribeAll(IEnumerable<FilterCondition> conditions, bool matchAll, bool nested)
    {
        var parts = conditions.Where(c => !c.IsEmpty).Select(c => c.Describe()).ToList();
        if (parts.Count == 0) return "（条件なし）";
        var text = string.Join(matchAll ? " かつ " : " または ", parts);
        return nested && parts.Count > 1 ? $"（{text}）" : text;
    }

    // ---- 旧形式（1 条件に 1 タグ、Exclude で否定）の読み込み用。書き出しはしない ----

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Tag? Tag
    {
        get => null;
        set { if (value != null && !Tags.Contains(value)) Tags.Add(value); }
    }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Exclude
    {
        get => false;
        set { if (value) Operator = ConditionOperator.None; }
    }
}
