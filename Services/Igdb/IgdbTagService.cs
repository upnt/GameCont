using System.Text.Json;
using System.Text.RegularExpressions;
using GameCont.Models;

namespace GameCont.Services.Igdb;

public sealed record IgdbCandidate(long Id, string Name, int? Year)
{
    public string Display => Year is { } y ? $"{Name}（{y}）" : Name;
}

/// <summary>ライブラリのゲームを IGDB と照合し、タグを付ける</summary>
public sealed partial class IgdbTagService(IgdbClient client)
{
    const int BatchSize = 200;

    /// <summary>
    /// 照合とタグ変換の版。上げると、それより古い版のゲームを次回の取得時に処理し直す
    /// （自動照合は照合からやり直し、手動で選んだ照合はタグだけ取り直す）。
    /// 2: 名前検索で先頭の候補を採用せず、名前の近さで選ぶようにした
    /// 3: キーワードの同義語表を導入した（pvp / online pvp / competitive → 対人戦 など）
    /// 4: 最大プレイ人数を取得するようにした
    /// 5: 画像を取得するようにした
    /// </summary>
    public const int MatcherVersion = 5;

    /// <summary>名前の近さ（0〜1）がこれ未満の候補は採用しない</summary>
    const double MinNameSimilarity = 0.8;

    const string DetailFields =
        "fields name,genres.name,themes.name,game_modes.name,player_perspectives.name," +
        "keywords.name,franchise.name,franchises.name,collections.name,multiplayer_modes.*," +
        "artworks.image_id,screenshots.image_id,cover.image_id;";

    /// <summary>保存済みの認証情報からサービスを作る。未設定なら null</summary>
    public static IgdbTagService? FromStoredCredentials() =>
        IgdbCredentialStore.Load() is { } credentials ? new IgdbTagService(new IgdbClient(credentials)) : null;

    /// <summary>
    /// まだ照合していないゲームのタグを取得する。UI スレッドから呼ぶこと（Game を直接更新する）。
    /// 戻り値はタグを取得できたゲームの数。
    /// </summary>
    public async Task<int> FetchMissingAsync(IReadOnlyList<Game> games, IProgress<string>? progress, CancellationToken ct = default)
    {
        // 手動で選んだ照合は残し、タグだけを今の変換表で取り直す
        var manualOutdated = games
            .Where(g => g.Igdb is { IsManualMatch: true, GameId: not null } && g.Igdb.MatcherVersion < MatcherVersion)
            .ToList();
        if (manualOutdated.Count > 0)
        {
            progress?.Report("IGDB: 手動で選んだゲームのタグを更新しています...");
            var refreshed = await FetchDetailsAsync(manualOutdated.Select(g => g.Igdb!.GameId!.Value).Distinct(), ct);
            foreach (var game in manualOutdated)
            {
                if (!refreshed.TryGetValue(game.Igdb!.GameId!.Value, out var info)) continue;
                info.IsManualMatch = true;
                info.MatcherVersion = MatcherVersion;
                game.Igdb = info;
            }
        }

        // 未照合のゲームと、古い版で自動照合したゲーム
        var targets = games
            .Where(g => g.Igdb == null || (!g.Igdb.IsManualMatch && g.Igdb.MatcherVersion < MatcherVersion))
            .ToList();
        if (targets.Count == 0) return manualOutdated.Count;

        // 1. Steam のゲームは appid で正確に照合する
        progress?.Report("IGDB: Steam のゲームを照合しています...");
        var steamTargets = targets
            .Select(g => (Game: g, AppId: SteamAppId(g)))
            .Where(x => x.AppId != null)
            .ToList();
        var matches = new Dictionary<Game, long>();
        foreach (var chunk in steamTargets.Chunk(BatchSize))
        {
            var byAppId = await LookupSteamAsync(chunk.Select(x => x.AppId!), ct);
            foreach (var (game, appId) in chunk)
                if (byAppId.TryGetValue(appId!, out var id)) matches[game] = id;
        }

        // 2. それ以外（と Steam で見つからなかったもの）は名前で検索する
        var byName = targets.Where(g => !matches.ContainsKey(g)).ToList();
        for (var i = 0; i < byName.Count; i++)
        {
            progress?.Report($"IGDB: 名前で検索しています（{i + 1}/{byName.Count}）...");
            if (await FindByNameAsync(byName[i].Name, ct) is { } id) matches[byName[i]] = id;
        }

        // 3. 詳細をまとめて取得してタグにする
        progress?.Report("IGDB: タグを取得しています...");
        var details = await FetchDetailsAsync(matches.Values.Distinct(), ct);
        var found = manualOutdated.Count;
        foreach (var game in targets)
        {
            if (matches.TryGetValue(game, out var id) && details.TryGetValue(id, out var info))
            {
                info.MatcherVersion = MatcherVersion;
                game.Igdb = info;
                found++;
            }
            else
            {
                // 見つからなかったことも記録し、毎回検索し直さないようにする
                game.Igdb = new IgdbInfo { MatcherVersion = MatcherVersion };
            }
        }
        return found;
    }

    /// <summary>名前で IGDB を検索する（編集画面の候補表示にも使う）</summary>
    public async Task<IReadOnlyList<IgdbCandidate>> SearchAsync(string name, int limit = 10, CancellationToken ct = default)
    {
        var query = CleanName(name);
        if (query.Length == 0) return [];

        var result = await client.QueryAsync("games",
            $"search {IgdbClient.Quote(query)}; fields name,first_release_date; where version_parent = null; limit {limit};", ct);
        return result.EnumerateArray()
            .Select(g => new IgdbCandidate(
                g.GetProperty("id").GetInt64(),
                g.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                g.TryGetProperty("first_release_date", out var d) && d.TryGetInt64(out var unix)
                    ? DateTimeOffset.FromUnixTimeSeconds(unix).Year
                    : null))
            .ToList();
    }

    /// <summary>
    /// 名前で検索し、名前（別名・地域ごとの名前を含む）が十分に近い候補を返す。
    /// IGDB の検索はあいまいで、先頭の候補が別のゲームのことがあるため（例: VALORANT → Grit &amp; Valor）、
    /// 近い候補がなければ null を返す。間違ったタグが付くよりは、付かないほうがよい。
    /// </summary>
    public async Task<long?> FindByNameAsync(string name, CancellationToken ct = default)
    {
        var query = CleanName(name);
        if (query.Length == 0) return null;

        var result = await client.QueryAsync("games",
            $"search {IgdbClient.Quote(query)}; fields name,alternative_names.name,game_localizations.name; " +
            "where version_parent = null & parent_game = null; limit 20;", ct); // 版違い・DLC・追加パックを除く

        var target = NormalizeForMatch(query);
        long? bestId = null;
        var bestScore = 0.0;
        foreach (var game in result.EnumerateArray())
        {
            var names = new List<string>();
            if (game.TryGetProperty("name", out var n) && n.GetString() is { } main) names.Add(main);
            names.AddRange(Names(game, "alternative_names"));
            names.AddRange(Names(game, "game_localizations"));

            var score = names.Select(x => Similarity(target, NormalizeForMatch(x))).DefaultIfEmpty(0).Max();
            if (score > bestScore)
            {
                bestScore = score;
                bestId = game.GetProperty("id").GetInt64();
            }
        }
        return bestScore >= MinNameSimilarity ? bestId : null;
    }

    /// <summary>指定した IGDB のゲームの情報を取得する（候補から手動で選んだとき用）</summary>
    public async Task<IgdbInfo?> FetchByIdAsync(long id, bool manualMatch, CancellationToken ct = default)
    {
        var details = await FetchDetailsAsync([id], ct);
        if (!details.TryGetValue(id, out var info)) return null;
        info.IsManualMatch = manualMatch;
        info.MatcherVersion = MatcherVersion;
        return info;
    }

    async Task<Dictionary<string, long>> LookupSteamAsync(IEnumerable<string> appIds, CancellationToken ct)
    {
        var uids = string.Join(",", appIds.Select(IgdbClient.Quote));
        var map = new Dictionary<string, long>();

        // external_game_source が現行のフィールド。古い category でも試す（Steam はどちらも 1）
        foreach (var sourceField in new[] { "external_game_source", "category" })
        {
            JsonElement result;
            try
            {
                result = await client.QueryAsync("external_games",
                    $"fields game,uid; where uid = ({uids}) & {sourceField} = 1; limit 500;", ct);
            }
            catch (IgdbException)
            {
                continue;
            }
            foreach (var e in result.EnumerateArray())
            {
                if (e.TryGetProperty("uid", out var uid) && e.TryGetProperty("game", out var game) && game.TryGetInt64(out var id))
                    map.TryAdd(uid.GetString() ?? "", id);
            }
            if (map.Count > 0) break;
        }
        return map;
    }

    async Task<Dictionary<long, IgdbInfo>> FetchDetailsAsync(IEnumerable<long> ids, CancellationToken ct)
    {
        var result = new Dictionary<long, IgdbInfo>();
        foreach (var chunk in ids.Chunk(BatchSize))
        {
            var json = await client.QueryAsync("games",
                $"{DetailFields} where id = ({string.Join(",", chunk)}); limit 500;", ct);
            foreach (var g in json.EnumerateArray())
            {
                var id = g.GetProperty("id").GetInt64();
                result[id] = new IgdbInfo
                {
                    GameId = id,
                    MatchedName = g.TryGetProperty("name", out var n) ? n.GetString() : null,
                    MaxPlayers = MaxPlayersOf(g),
                    CoverUrl = CoverUrlOf(g),
                    Tags = BuildTags(g),
                };
            }
        }
        return result;
    }

    /// <summary>
    /// 対戦・協力、オンライン・ローカル、機種ごとの最大人数のうち、いちばん大きいもの。
    /// 1 以下は未入力とみなし、何もなければ null を返す。
    /// </summary>
    static int? MaxPlayersOf(JsonElement game)
    {
        if (!game.TryGetProperty("multiplayer_modes", out var modes) || modes.ValueKind != JsonValueKind.Array) return null;
        var max = 0;
        foreach (var mode in modes.EnumerateArray().Where(m => m.ValueKind == JsonValueKind.Object))
        {
            foreach (var field in new[] { "onlinemax", "onlinecoopmax", "offlinemax", "offlinecoopmax" })
            {
                if (mode.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n))
                    max = Math.Max(max, n);
            }
        }
        return max > 1 ? max : null;
    }

    /// <summary>カードは横長なので、アートワーク → スクリーンショット → 縦長のカバーの順に使う</summary>
    public static string? CoverUrlOf(JsonElement game)
    {
        foreach (var field in new[] { "artworks", "screenshots", "cover" })
        {
            if (!game.TryGetProperty(field, out var value)) continue;
            var image = value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().FirstOrDefault() : value;
            if (image.ValueKind == JsonValueKind.Object && image.TryGetProperty("image_id", out var v)
                && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } id
                && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
                return $"https://images.igdb.com/igdb/image/upload/{(field == "cover" ? "t_cover_big" : "t_screenshot_med")}/{id}.jpg";
        }
        return null;
    }

    static List<Tag> BuildTags(JsonElement game)
    {
        var tags = new List<Tag>();

        void AddTranslated(string field, TagKind kind, bool dropUntranslated)
        {
            foreach (var name in Names(game, field))
            {
                var ja = TagInfo.Translate(kind, name);
                if (ja != null) tags.Add(new Tag(kind, ja));
                else if (!dropUntranslated) tags.Add(new Tag(kind, name));
            }
        }

        AddTranslated("genres", TagKind.Genre, dropUntranslated: false);
        AddTranslated("themes", TagKind.Theme, dropUntranslated: false);
        AddTranslated("game_modes", TagKind.GameMode, dropUntranslated: false);
        AddTranslated("player_perspectives", TagKind.Perspective, dropUntranslated: false);
        // キーワードは数が多く英語のみのため、翻訳表にあるものだけを採用する
        AddTranslated("keywords", TagKind.Keyword, dropUntranslated: true);

        // シリーズ名は IGDB に日本語名がないため英語のまま使う
        foreach (var field in new[] { "franchise", "franchises", "collections" })
            foreach (var name in Names(game, field))
                tags.Add(new Tag(TagKind.Series, name));

        return tags.Distinct().ToList();
    }

    /// <summary>展開済みのフィールド（オブジェクトまたはその配列）から name を取り出す</summary>
    static IEnumerable<string> Names(JsonElement game, string field)
    {
        if (!game.TryGetProperty(field, out var value)) yield break;
        var items = value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToList() : [value];
        foreach (var item in items)
        {
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("name", out var n)
                && n.GetString() is { Length: > 0 } name)
                yield return name.Trim();
        }
    }

    static string? SteamAppId(Game game) =>
        game.Id.StartsWith("steam:", StringComparison.Ordinal) ? game.Id["steam:".Length..] : null;

    /// <summary>比較用に、全角/半角と大文字/小文字をそろえ、記号と空白を取り除く</summary>
    public static string NormalizeForMatch(string s) =>
        new(CleanName(s).Normalize(System.Text.NormalizationForm.FormKC).ToLowerInvariant()
            .Where(char.IsLetterOrDigit).ToArray());

    /// <summary>2 つの名前の近さ（1 で完全一致）。編集距離を長い方の文字数で割って求める</summary>
    public static double Similarity(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 1;

        var prev = new int[b.Length + 1];
        var curr = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) prev[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            curr[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }
        return 1.0 - (double)prev[b.Length] / Math.Max(a.Length, b.Length);
    }

    /// <summary>検索用に商標記号や余分な空白を取り除く</summary>
    static string CleanName(string name) =>
        WhitespaceRegex().Replace(name.Replace("™", "").Replace("®", "").Replace("©", ""), " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
