namespace GameCont.Models;

/// <summary>タグの名前の変更・統合のルール（From のタグを To として扱う）</summary>
public sealed class TagAlias
{
    public Tag From { get; set; } = TagInfo.Favorite;
    public Tag To { get; set; } = TagInfo.Favorite;
}

/// <summary>
/// ライブラリ全体に効くタグのルール。
/// - Aliases: 名前の変更・統合（Hydrus の「siblings」と同じ考え方。IGDB から取り直しても新しい名前で付き、解除もできる）
/// - Hidden: すべてのゲームから外したタグ（取り直しても復活させない。戻すこともできる）
/// </summary>
public sealed class TagRules
{
    /// <summary>今のライブラリのルール（<see cref="Game.GetTags"/> から参照する）</summary>
    public static TagRules Current { get; set; } = new();

    public List<TagAlias> Aliases { get; set; } = [];

    public List<Tag> Hidden { get; set; } = [];

    /// <summary>名前の変更・統合をたどって、最終的なタグを返す</summary>
    public Tag Resolve(Tag tag)
    {
        // ルールが循環していても止まるよう、たどる回数に上限を設ける
        for (var i = 0; i < 16; i++)
        {
            var alias = Aliases.FirstOrDefault(a => a.From == tag);
            if (alias == null) return tag;
            tag = alias.To;
        }
        return tag;
    }

    public bool IsHidden(Tag tag) => Hidden.Contains(tag);
}
