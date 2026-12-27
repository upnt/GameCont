using System.Text.Json.Serialization;

namespace GameCont.Models;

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
    /// <summary>画面で作れる入れ子の深さ（条件全体を 1 段目と数える）</summary>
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
