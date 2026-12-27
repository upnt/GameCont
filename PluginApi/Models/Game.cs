using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Windows.Media;
using GameCont.Services;

namespace GameCont.Models;

public class Game : INotifyPropertyChanged
{
    string _name = "";
    string? _customName;
    string? _executablePath;
    string? _iconPath;
    string? _coverUrl;
    string? _customCover;
    IgdbInfo? _igdb;
    bool _isFavorite;
    bool _isHidden;
    bool _isRunning;
    DateTime? _lastPlayed;
    int _playCount;
    long _playSeconds;
    ImageSource? _icon;
    bool _iconLoaded;

    /// <summary>"steam:570" のような、プラットフォーム内で一意なID</summary>
    public string Id { get; set; } = "";
    public string Platform { get; set; } = "";
    public bool IsManual { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.Now;

    public string Name
    {
        get => _name;
        set { _name = value; Notify(); NotifyNameChanged(); }
    }

    /// <summary>ユーザーが付けた表示名（自動検出された名前を上書き）</summary>
    public string? CustomName
    {
        get => _customName;
        set { _customName = value; Notify(); NotifyNameChanged(); }
    }

    public string? InstallPath { get; set; }
    public string? Arguments { get; set; }
    public string? WorkingDirectory { get; set; }
    public string? LaunchUri { get; set; }

    public string? ExecutablePath
    {
        get => _executablePath;
        set { _executablePath = value; ResetIcon(); }
    }

    /// <summary>アイコン抽出に使うファイル（未指定なら ExecutablePath）</summary>
    public string? IconPath
    {
        get => _iconPath;
        set { _iconPath = value; ResetIcon(); }
    }

    public string? CoverUrl
    {
        get => _coverUrl;
        set { _coverUrl = value; Notify(); Notify(nameof(DisplayCover)); }
    }

    public string? CustomCover
    {
        get => _customCover;
        set { _customCover = value; Notify(); Notify(nameof(DisplayCover)); }
    }

    public bool IsFavorite
    {
        get => _isFavorite;
        set { _isFavorite = value; Notify(); }
    }

    public bool IsHidden
    {
        get => _isHidden;
        set { _isHidden = value; Notify(); }
    }

    public DateTime? LastPlayed
    {
        get => _lastPlayed;
        set { _lastPlayed = value; Notify(); }
    }

    public int PlayCount
    {
        get => _playCount;
        set { _playCount = value; Notify(); }
    }

    public long PlaySeconds
    {
        get => _playSeconds;
        set { _playSeconds = value; Notify(); }
    }

    /// <summary>ユーザーがこのゲームに足したタグ（種類は問わない。マイタグも含む）</summary>
    public List<Tag> AddedTags { get; set; } = [];

    /// <summary>自動で付くが、ユーザーがこのゲームから外したタグ（取り直しても復活させない）</summary>
    public List<Tag> RemovedTags { get; set; } = [];

    /// <summary>旧形式（マイタグを文字列で持っていた）の読み込み用。書き出しはしない</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? ManualTags
    {
        get => null;
        set
        {
            foreach (var name in value ?? [])
                if (!string.IsNullOrWhiteSpace(name)) AddedTags.Add(new Tag(TagKind.Manual, name.Trim()));
        }
    }

    /// <summary>IGDB から取得した情報。未取得なら null</summary>
    public IgdbInfo? Igdb
    {
        get => _igdb;
        set { _igdb = value; Notify(); Notify(nameof(DisplayCover)); }
    }

    /// <summary>
    /// ユーザーが入力した遊べる人数（「1, 4」「2-4」「8+」など。<see cref="PlayerCounts"/> の書式）。
    /// IGDB の値より優先する。未入力なら null
    /// </summary>
    public string? PlayerCount { get; set; }

    /// <summary>
    /// 旧形式（最大人数だけを持っていた）の読み込み用。書き出しはしない。
    /// 1 人で遊べるかを <see cref="Igdb"/> で判断するため、JSON では Igdb より後にあること。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxPlayers
    {
        get => null;
        set
        {
            if (value is not { } max || PlayerCount != null) return;
            var solo = max == 1 || (Igdb?.Tags.Contains(TagInfo.SinglePlayer) ?? false);
            PlayerCount = PlayerCounts.Format([(solo ? 1 : 2, max)]);
        }
    }

    /// <summary>自動で付くタグ（プラットフォーム・IGDB・プレイ人数）。名前の変更ルールを適用した後のもの</summary>
    public IEnumerable<Tag> AutoTags() => AutoTags(Platform, Igdb, PlayerCount);

    public static IEnumerable<Tag> AutoTags(string platform, IgdbInfo? igdb, string? playerCount)
    {
        var rules = TagRules.Current;
        var raw = (igdb?.Tags ?? []).AsEnumerable();
        if (!string.IsNullOrWhiteSpace(platform)) raw = raw.Prepend(new Tag(TagKind.Platform, platform));
        raw = raw.Concat(TagInfo.PlayerCountTags(playerCount, igdb));
        return raw.Select(rules.Resolve).Distinct();
    }

    /// <summary>実際に適用されるタグ（状態・自動 − 外したもの ＋ 足したもの）</summary>
    public IEnumerable<Tag> GetTags() =>
        ComputeTags(Platform, Igdb, PlayerCount, AddedTags, RemovedTags, IsFavorite, IsHidden, IsManual);

    /// <summary>編集中の値からも同じ計算ができるよう、材料を引数で受け取る版</summary>
    public static IEnumerable<Tag> ComputeTags(string platform, IgdbInfo? igdb, string? playerCount, IEnumerable<Tag> added, IEnumerable<Tag> removed,
        bool favorite, bool hidden, bool manual)
    {
        var rules = TagRules.Current;
        var removedSet = removed.ToHashSet();
        var result = new List<Tag>();
        if (favorite) result.Add(TagInfo.Favorite);
        if (hidden) result.Add(TagInfo.Hidden);
        if (manual) result.Add(TagInfo.ManuallyAdded);
        result.AddRange(AutoTags(platform, igdb, playerCount).Where(t => !rules.IsHidden(t) && !removedSet.Contains(t)));
        result.AddRange(added.Select(rules.Resolve));
        return result.Distinct();
    }

    [JsonIgnore]
    public bool IsRunning
    {
        get => _isRunning;
        set { _isRunning = value; Notify(); }
    }

    [JsonIgnore]
    public string DisplayName => string.IsNullOrWhiteSpace(CustomName) ? Name : CustomName;

    /// <summary>カードに出す画像。ユーザーの設定 → ストアの画像 → IGDB の画像の順に使う</summary>
    [JsonIgnore]
    public string? DisplayCover =>
        !string.IsNullOrWhiteSpace(CustomCover) ? CustomCover
        : !string.IsNullOrWhiteSpace(CoverUrl) ? CoverUrl
        : Igdb?.CoverUrl;

    [JsonIgnore]
    public string Initial => DisplayName.Length > 0 ? DisplayName[..1].ToUpperInvariant() : "?";

    [JsonIgnore]
    public Brush PlatformBrush => PlatformInfo.GetBrush(Platform);

    [JsonIgnore]
    public ImageSource? Icon
    {
        get
        {
            if (!_iconLoaded)
            {
                _iconLoaded = true;
                _icon = IconHelper.Get(IconPath ?? ExecutablePath);
            }
            return _icon;
        }
    }

    /// <summary>再スキャン結果でインストール情報を更新する（ユーザーデータは保持）</summary>
    public void UpdateFrom(Game scanned)
    {
        Name = scanned.Name;
        InstallPath = scanned.InstallPath;
        ExecutablePath = scanned.ExecutablePath;
        Arguments = scanned.Arguments;
        WorkingDirectory = scanned.WorkingDirectory;
        LaunchUri = scanned.LaunchUri;
        IconPath = scanned.IconPath;
        CoverUrl = scanned.CoverUrl;
    }

    void NotifyNameChanged()
    {
        Notify(nameof(DisplayName));
        Notify(nameof(Initial));
    }

    void ResetIcon()
    {
        _iconLoaded = false;
        _icon = null;
        Notify(nameof(Icon));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
