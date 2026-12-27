namespace GameCont.Models;

/// <summary>タグの種類名と、アプリが付ける基本のタグ</summary>
public static class TagInfo
{
    public static readonly Tag Favorite = new(TagKind.Status, "お気に入り");
    public static readonly Tag Hidden = new(TagKind.Status, "非表示");
    public static readonly Tag ManuallyAdded = new(TagKind.Status, "手動追加");

    /// <summary>ユーザーがタグを作ったり変えたりできる種類（ゲームの情報から決まるもの = <see cref="IsDerived"/> は除く）</summary>
    public static readonly TagKind[] EditableKinds =
        [TagKind.Genre, TagKind.Theme, TagKind.GameMode, TagKind.Perspective, TagKind.Keyword, TagKind.Series, TagKind.Manual];

    /// <summary>状態・プラットフォーム・プレイ人数のように、ゲームの情報から決まる種類か（名前の変更や作成はできない）</summary>
    public static bool IsDerived(TagKind kind) => kind is TagKind.Status or TagKind.Platform or TagKind.PlayerCount;

    /// <summary>マルチプレイ対応なのに、最大人数が分からないゲームに付くタグ</summary>
    public static readonly Tag UnknownPlayerCount = new(TagKind.PlayerCount, "人数不明");

    /// <summary>この人数からは「8人以上で遊べる」にまとめる</summary>
    const int ManyPlayers = 8;

    /// <summary>
    /// 遊べる人数のタグを、人数ごとに 1 つずつ作る（1〜4 人なら「1人で遊べる」〜「4人で遊べる」）。
    /// 「4人で遊べる」だけで、最大 4 人のゲームも 10 人のゲームも見つかる。
    /// </summary>
    /// <param name="entered">ユーザーが入力した遊べる人数（<see cref="PlayerCounts"/> の書式）。あればこれだけで決める</param>
    public static IEnumerable<Tag> PlayerCountTags(string? entered, IgdbInfo? igdb)
    {
        if (PlayerCounts.Parse(entered) is { } ranges) return CountTags(ranges);

        // IGDB で分かるのは最大人数だけなので、2 人から最大人数まで遊べるとみなす
        var modes = (igdb?.Tags ?? []).Where(t => t.Kind == TagKind.GameMode).ToList();
        var tags = new List<Tag>();
        if (modes.Contains(SinglePlayer)) tags.AddRange(CountTags([(1, 1)]));
        if (igdb?.MaxPlayers is { } max) tags.AddRange(CountTags([(2, max)]));
        else if (modes.Any(t => t != SinglePlayer)) tags.Add(UnknownPlayerCount);
        return tags;
    }

    static IEnumerable<Tag> CountTags(List<(int Min, int Max)> ranges)
    {
        for (var n = 1; n < ManyPlayers; n++)
            if (ranges.Any(r => r.Min <= n && n <= r.Max)) yield return new Tag(TagKind.PlayerCount, $"{n}人で遊べる");
        if (ranges.Any(r => r.Max >= ManyPlayers)) yield return new Tag(TagKind.PlayerCount, $"{ManyPlayers}人以上で遊べる");
    }

    public static readonly Tag SinglePlayer = new(TagKind.GameMode, "シングルプレイヤー");

    public static string KindLabel(TagKind kind) => kind switch
    {
        TagKind.Platform => "プラットフォーム",
        TagKind.Status => "状態",
        TagKind.Genre => "ジャンル",
        TagKind.Theme => "テーマ",
        TagKind.GameMode => "プレイモード",
        TagKind.PlayerCount => "プレイ人数",
        TagKind.Perspective => "視点",
        TagKind.Keyword => "キーワード",
        TagKind.Series => "シリーズ",
        TagKind.Manual => "マイタグ",
        _ => kind.ToString(),
    };
}
