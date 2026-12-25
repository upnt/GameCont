namespace GameCont.Models;

/// <summary>タグの種類名、基本タグ、IGDB の英語名を日本語にする翻訳表</summary>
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

    /// <summary>
    /// IGDB の英語名を日本語にする。翻訳がなければ null。
    /// IGDB には名前の日本語版を取得する仕組みがないため、アプリ側で翻訳表を持つ。
    /// </summary>
    public static string? Translate(TagKind kind, string englishName)
    {
        if (kind == TagKind.Keyword)
            return Keywords.TryGetValue(NormalizeKeyword(englishName), out var keyword) ? keyword : null;

        var table = kind switch
        {
            TagKind.Genre => Genres,
            TagKind.Theme => Themes,
            TagKind.GameMode => GameModes,
            TagKind.Perspective => Perspectives,
            _ => null,
        };
        return table != null && table.TryGetValue(englishName.Trim(), out var ja) ? ja : null;
    }

    /// <summary>
    /// キーワードの表記ゆれをそろえる（大文字/小文字、ハイフン・下線・スラッシュ、連続した空白）。
    /// 例: "Free-to-Play" と "free to play" を同じものとして扱う。
    /// </summary>
    public static string NormalizeKeyword(string keyword) =>
        string.Join(' ', keyword.ToLowerInvariant()
            .Replace('-', ' ').Replace('_', ' ').Replace('/', ' ')
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));

    static readonly Dictionary<string, string> Genres = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Point-and-click"] = "ポイント＆クリック",
        ["Fighting"] = "格闘",
        ["Shooter"] = "シューター",
        ["Music"] = "音楽",
        ["Platform"] = "プラットフォーマー",
        ["Puzzle"] = "パズル",
        ["Racing"] = "レース",
        ["Real Time Strategy (RTS)"] = "リアルタイムストラテジー",
        ["Role-playing (RPG)"] = "RPG",
        ["Simulator"] = "シミュレーション",
        ["Sport"] = "スポーツ",
        ["Strategy"] = "ストラテジー",
        ["Turn-based strategy (TBS)"] = "ターン制ストラテジー",
        ["Tactical"] = "タクティカル",
        ["Hack and slash/Beat 'em up"] = "ハクスラ・ベルトスクロール",
        ["Quiz/Trivia"] = "クイズ",
        ["Pinball"] = "ピンボール",
        ["Adventure"] = "アドベンチャー",
        ["Indie"] = "インディー",
        ["Arcade"] = "アーケード",
        ["Visual Novel"] = "ビジュアルノベル",
        ["Card & Board Game"] = "カード・ボードゲーム",
        ["MOBA"] = "MOBA",
    };

    static readonly Dictionary<string, string> Themes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Action"] = "アクション",
        ["Fantasy"] = "ファンタジー",
        ["Science fiction"] = "SF",
        ["Horror"] = "ホラー",
        ["Thriller"] = "スリラー",
        ["Survival"] = "サバイバル",
        ["Historical"] = "歴史",
        ["Stealth"] = "ステルス",
        ["Comedy"] = "コメディ",
        ["Business"] = "ビジネス",
        ["Drama"] = "ドラマ",
        ["Non-fiction"] = "ノンフィクション",
        ["Sandbox"] = "サンドボックス",
        ["Educational"] = "教育",
        ["Kids"] = "キッズ",
        ["Open world"] = "オープンワールド",
        ["Warfare"] = "戦争",
        ["Party"] = "パーティー",
        ["4X (explore, expand, exploit, and exterminate)"] = "4X",
        ["Erotic"] = "アダルト",
        ["Mystery"] = "ミステリー",
        ["Romance"] = "恋愛",
    };

    static readonly Dictionary<string, string> GameModes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Single player"] = "シングルプレイヤー",
        ["Multiplayer"] = "マルチプレイヤー",
        ["Co-operative"] = "協力プレイ",
        ["Split screen"] = "画面分割",
        ["Massively Multiplayer Online (MMO)"] = "MMO",
        ["Battle Royale"] = "バトルロイヤル",
    };

    static readonly Dictionary<string, string> Perspectives = new(StringComparer.OrdinalIgnoreCase)
    {
        ["First person"] = "一人称視点",
        ["Third person"] = "三人称視点",
        ["Bird view / Isometric"] = "見下ろし視点",
        ["Side view"] = "横視点",
        ["Text"] = "テキスト",
        ["Auditory"] = "音声",
        ["Virtual Reality"] = "VR",
    };

    /// <summary>
    /// キーワードは数が膨大で、同じ意味でも表記がばらばら（例: pvp / online pvp / competitive / つづり誤りの competitve）。
    /// そこで「タグ名 → 同じ意味の英語キーワード」の同義語表を持ち、どれか 1 つでもあればそのタグを付ける。
    /// 表にないキーワードはタグにしない（英語のキーワードが大量に並ぶのを防ぐ）。
    /// キーワードは <see cref="NormalizeKeyword"/> で表記をそろえてから照合する。
    /// </summary>
    static readonly (string Tag, string[] Synonyms)[] KeywordGroups =
    [
        // 対戦・協力の形式（ジャンルやプレイモードでは区別できないため特に重要）
        ("対人戦", ["pvp", "online pvp", "pvp combat", "player versus player", "player vs player", "competitive",
                  "competitve", "competitive multiplayer", "ranked", "ranked matches", "ranked play",
                  "5v5", "6v6", "4v4", "3v3", "team deathmatch", "deathmatch", "capture the flag", "bomb defusal mode"]),
        ("PvE", ["pve", "player versus environment", "player vs environment"]),
        ("チーム戦", ["team based", "team based multiplayer", "squad based", "squad based shooter", "squad", "squad play"]),
        ("ヒーローシューター", ["hero shooter", "hero based shooter", "hero based", "class based", "class based shooter"]),
        ("タクティカルシューター", ["tactical shooter", "tactical fps"]),
        ("ルーターシューター", ["looter shooter"]),
        ("バトルロイヤル", ["battle royale", "battle royale shooter"]),
        ("eスポーツ", ["esports", "e sports", "electronic sports"]),
        ("オンライン協力", ["online co op", "online coop", "online co operative", "online cooperative"]),
        ("ローカル協力", ["local co op", "local coop", "couch co op", "couch coop"]),
        ("ローカルマルチ", ["local multiplayer", "couch multiplayer", "split screen multiplayer"]),
        ("正体隠匿", ["social deduction", "hidden role", "traitor"]),

        // 遊び方・システム
        ("ローグライク", ["roguelike", "rogue like"]),
        ("ローグライト", ["roguelite", "rogue lite"]),
        ("メトロイドヴァニア", ["metroidvania"]),
        ("ソウルライク", ["soulslike", "souls like", "soulsborne"]),
        ("デッキ構築", ["deckbuilding", "deck building", "deckbuilder", "deck builder"]),
        ("クラフト", ["crafting", "crafting system"]),
        ("拠点建築", ["base building"]),
        ("街づくり", ["city builder", "city building"]),
        ("コロニーシム", ["colony sim", "colony simulation"]),
        ("自動化", ["automation", "factory building"]),
        ("経営", ["management", "business management"]),
        ("タワーディフェンス", ["tower defense", "tower defence"]),
        ("オートバトラー", ["auto battler", "autobattler"]),
        ("グランドストラテジー", ["grand strategy"]),
        ("弾幕", ["bullet hell", "danmaku"]),
        ("自動生成", ["procedural generation", "procedurally generated"]),
        ("パーマデス", ["permadeath", "permanent death"]),
        ("オープンワールド", ["open world"]),
        ("探索", ["exploration"]),
        ("ダンジョン探索", ["dungeon crawler", "dungeon crawl"]),
        ("ターン制バトル", ["turn based combat", "turn based battles"]),
        ("アクションRPG", ["action rpg", "arpg"]),
        ("JRPG", ["jrpg", "japanese rpg"]),
        ("MMORPG", ["mmorpg"]),
        ("3Dプラットフォーマー", ["3d platformer"]),
        ("パズルプラットフォーマー", ["puzzle platformer"]),
        ("リズム", ["rhythm", "rhythm game"]),
        ("カードゲーム", ["card game", "collectible card game", "ccg"]),
        ("恋愛シミュレーション", ["dating sim", "dating simulation"]),
        ("放置ゲーム", ["idle", "idle game", "clicker", "incremental"]),
        ("農業", ["farming", "farming sim"]),
        ("釣り", ["fishing"]),
        ("料理", ["cooking"]),
        ("パルクール", ["parkour"]),
        ("物理演算", ["physics", "physics based"]),
        ("ミリタリー", ["military", "modern warfare"]),
        ("スナイパー", ["sniper"]),
        ("基本無料", ["free to play", "f2p"]),
        ("早期アクセス", ["early access"]),
        ("マルチエンディング", ["multiple endings"]),
        ("ストーリー重視", ["story rich", "story driven"]),
        ("高難度", ["difficult", "challenging", "high difficulty"]),

        // 雰囲気・題材
        ("ドット絵", ["pixel art", "pixel graphics"]),
        ("サバイバルホラー", ["survival horror"]),
        ("心理ホラー", ["psychological horror"]),
        ("ゾンビ", ["zombies", "zombie"]),
        ("ポストアポカリプス", ["post apocalyptic", "post apocalypse"]),
        ("サイバーパンク", ["cyberpunk"]),
        ("スチームパンク", ["steampunk"]),
        ("宇宙", ["space", "outer space"]),
        ("タイムトラベル", ["time travel"]),
        ("海賊", ["pirates", "pirate"]),
        ("忍者", ["ninja", "ninjas"]),
        ("侍", ["samurai"]),
        ("ドラゴン", ["dragons", "dragon"]),
        ("吸血鬼", ["vampire", "vampires"]),
        ("魔法", ["magic"]),
        ("第二次世界大戦", ["world war ii", "world war 2", "ww2", "wwii"]),
        ("第一次世界大戦", ["world war i", "world war 1", "ww1", "wwi"]),
        ("アニメ風", ["anime", "anime style"]),
        ("かわいい", ["cute"]),
        ("リラックス", ["relaxing", "cozy"]),
        ("女性主人公", ["female protagonist"]),
    ];

    static readonly Dictionary<string, string> Keywords = KeywordGroups
        .SelectMany(g => g.Synonyms.Select(s => (Key: NormalizeKeyword(s), g.Tag)))
        .ToDictionary(x => x.Key, x => x.Tag);
}
