using GameCont.Models;

namespace GameCont.Services;

/// <summary>タグ管理画面から使う、ライブラリ全体のタグ操作</summary>
public static class TagService
{
    /// <summary>タグの出どころ</summary>
    public enum Source
    {
        /// <summary>プラットフォーム・状態など、ゲームの情報から自動で付くもの</summary>
        Basic,

        /// <summary>IGDB から取り込んだもの</summary>
        Imported,

        /// <summary>ユーザーが足したもの（マイタグなど）</summary>
        User,
    }

    public static Source SourceOf(LibraryService library, Tag tag)
    {
        if (TagInfo.IsDerived(tag.Kind)) return Source.Basic;
        return library.Games.Any(g => g.AutoTags().Contains(tag)) ? Source.Imported : Source.User;
    }

    /// <summary>
    /// すべてのゲームでタグの名前（と種類）を変える。変更先が既にあれば統合になる。
    /// 自動で付くタグにも効くよう名前の変更ルールとして記録し、足したタグ・外したタグ・フィルターセットの条件も書き換える。
    /// </summary>
    public static void Rename(LibraryService library, Tag from, Tag to)
    {
        if (from == to) return;
        var rules = library.Rules;

        // 以前 from へ向けていたルールは to へ付け替え、to → from のような循環は消す
        foreach (var alias in rules.Aliases.Where(a => a.To == from)) alias.To = to;
        rules.Aliases.RemoveAll(a => a.From == to || a.From == a.To);
        if (!rules.Aliases.Any(a => a.From == from)) rules.Aliases.Add(new TagAlias { From = from, To = to });
        Replace(rules.Hidden, from, to);

        foreach (var game in library.Games)
        {
            Replace(game.AddedTags, from, to);
            Replace(game.RemovedTags, from, to);
        }
        foreach (var condition in AllConditions(library.Forest))
            Replace(condition.Tags, from, to);
    }

    /// <summary>
    /// すべてのゲームからタグを外す。自動で付くタグは「外したタグ」として記録し（取り直しても復活しない）、
    /// 足したタグはそのまま消す。
    /// </summary>
    public static void Delete(LibraryService library, Tag tag)
    {
        if (SourceOf(library, tag) != Source.User && !library.Rules.Hidden.Contains(tag))
            library.Rules.Hidden.Add(tag);
        foreach (var game in library.Games)
        {
            game.AddedTags.Remove(tag);
            game.RemovedTags.Remove(tag);
        }
    }

    /// <summary>すべてのゲームから外したタグを戻す</summary>
    public static void Restore(LibraryService library, Tag tag) => library.Rules.Hidden.Remove(tag);

    /// <summary>名前の変更・統合のルールを解除する（自動で付くタグが元の名前に戻る）</summary>
    public static void RemoveAlias(LibraryService library, TagAlias alias) => library.Rules.Aliases.Remove(alias);

    /// <summary>このタグを条件に使っているフィルターセットの数</summary>
    public static int UsageInFilterSets(LibraryService library, Tag tag) =>
        library.Forest.AllSets().Count(c => Flatten(c.Conditions).Any(x => x.Tags.Contains(tag)));

    public static IEnumerable<FilterCondition> AllConditions(FilterForest forest) =>
        forest.AllSets().SelectMany(c => Flatten(c.Conditions));

    static IEnumerable<FilterCondition> Flatten(IEnumerable<FilterCondition> conditions) =>
        conditions.SelectMany(c => Flatten(c.Items ?? []).Prepend(c));

    static void Replace(List<Tag> list, Tag from, Tag to)
    {
        var index = list.IndexOf(from);
        if (index < 0) return;
        if (list.Contains(to)) list.RemoveAt(index); // 統合: 既に変更先があれば元を消すだけ
        else list[index] = to;
    }
}
