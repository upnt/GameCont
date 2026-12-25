using System.Text.Json.Serialization;

namespace GameCont.Models;

[JsonConverter(typeof(JsonStringEnumConverter<TagKind>))]
public enum TagKind
{
    Platform,
    Status,
    Genre,
    Theme,
    GameMode,
    PlayerCount,
    Perspective,
    Keyword,
    Series,
    Manual,
}

/// <summary>ゲームに付くタグ。種類と名前の組で同一性を判定する</summary>
public sealed record Tag(TagKind Kind, string Name)
{
    [JsonIgnore]
    public string KindLabel => TagInfo.KindLabel(Kind);

    /// <summary>「ジャンル: シューター」のような表示用の文字列</summary>
    [JsonIgnore]
    public string Display => $"{KindLabel}: {Name}";

    public override string ToString() => Display;
}
