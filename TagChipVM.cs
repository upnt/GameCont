using GameCont.Models;

namespace GameCont;

/// <summary>ゲームの編集画面に並べるタグのチップ</summary>
public sealed class TagChipVM(Tag tag, bool isUserAdded, string sourceLabel, bool canRemove)
{
    public Tag Tag { get; } = tag;

    /// <summary>自分で足したタグか（見た目で区別する）</summary>
    public bool IsUserAdded { get; } = isUserAdded;

    /// <summary>どこから付いたタグかの説明（ツールチップ）</summary>
    public string SourceLabel { get; } = sourceLabel;

    public bool CanRemove { get; } = canRemove;

    /// <summary>ゲームの情報から決まるタグ（状態・プラットフォームなど）は名前を変えられない</summary>
    public bool CanRename => !TagInfo.IsDerived(Tag.Kind);
}
