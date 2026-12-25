using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace GameCont.Services.Igdb;

public class IgdbException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// IGDB API v4 の最小限のクライアント。
/// 認証は Twitch のクライアントクレデンシャル方式で、リクエストは 1 秒あたり 4 回までに抑える。
/// </summary>
public sealed class IgdbClient
{
    const string TokenUrl = "https://id.twitch.tv/oauth2/token";
    const string ApiBase = "https://api.igdb.com/v4/";
    static readonly TimeSpan MinInterval = TimeSpan.FromMilliseconds(260);

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    // 間隔の制御とトークンはアプリ全体で共有する。
    // インスタンスごとに持つと、複数のクライアントが同時に動いたときに 1 秒 4 回の制限を超えうるため。
    // 同時に開くリクエストも 1 つだけにする（IGDB の上限は 8）。
    static readonly SemaphoreSlim Gate = new(1, 1);
    static DateTime _lastRequestAt;
    static readonly Dictionary<string, (string Token, DateTime ExpiresAt)> Tokens = [];

    readonly IgdbCredentials _credentials;

    public IgdbClient(IgdbCredentials credentials) => _credentials = credentials;

    /// <summary>Apicalypse クエリを送り、結果の JSON 配列を返す</summary>
    public async Task<JsonElement> QueryAsync(string endpoint, string query, CancellationToken ct = default)
    {
        await Gate.WaitAsync(ct);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                var wait = _lastRequestAt + MinInterval - DateTime.UtcNow;
                if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);

                var token = await GetTokenAsync(ct);
                using var request = new HttpRequestMessage(HttpMethod.Post, ApiBase + endpoint)
                {
                    Content = new StringContent(query, Encoding.UTF8, "text/plain"),
                };
                request.Headers.Add("Client-ID", _credentials.ClientId);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using var response = await Http.SendAsync(request, ct);
                _lastRequestAt = DateTime.UtcNow;

                if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
                {
                    Tokens.Remove(TokenKey); // トークン切れ → 取り直して 1 回だけ再試行
                    continue;
                }
                if (response.StatusCode == HttpStatusCode.TooManyRequests && attempt < 3)
                {
                    await Task.Delay(TimeSpan.FromSeconds(1 + attempt), ct);
                    continue;
                }

                var body = await response.Content.ReadAsStringAsync(ct);
                if (!response.IsSuccessStatusCode)
                    throw new IgdbException($"IGDB がエラーを返しました（{(int)response.StatusCode}）: {Truncate(body)}");

                using var doc = JsonDocument.Parse(body);
                return doc.RootElement.Clone();
            }
        }
        catch (HttpRequestException ex)
        {
            throw new IgdbException("IGDB に接続できませんでした: " + ex.Message, ex);
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>接続テスト。認証してジャンルを 1 件取得する</summary>
    public async Task TestAsync(CancellationToken ct = default) =>
        await QueryAsync("genres", "fields name; limit 1;", ct);

    /// <summary>トークンの共有キー。シークレットを変えたら別のトークンになるよう、両方から作る</summary>
    string TokenKey => _credentials.ClientId + "\n" + Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(_credentials.ClientSecret)));

    /// <summary>有効なトークンを返す。期限の 5 分前までは同じトークンを使い回す（Gate 内で呼ぶこと）</summary>
    async Task<string> GetTokenAsync(CancellationToken ct)
    {
        if (Tokens.TryGetValue(TokenKey, out var cached) && DateTime.UtcNow < cached.ExpiresAt) return cached.Token;

        // シークレットを URL に載せないよう、フォームの本文で送る
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = _credentials.ClientId,
            ["client_secret"] = _credentials.ClientSecret,
            ["grant_type"] = "client_credentials",
        });
        using var response = await Http.PostAsync(TokenUrl, content, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new IgdbException(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                ? "IGDB の認証に失敗しました。クライアント ID とシークレットを確認してください。"
                : $"IGDB の認証サーバーがエラーを返しました（{(int)response.StatusCode}）。");
        }

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        var token = root.GetProperty("access_token").GetString()
                    ?? throw new IgdbException("IGDB の認証応答にトークンがありませんでした。");
        var expiresIn = root.TryGetProperty("expires_in", out var e) && e.TryGetInt64(out var s) ? s : 3600;
        Tokens[TokenKey] = (token, DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn - 300)));
        return token;
    }

    /// <summary>Apicalypse の文字列リテラルにする（引用符と改行を無害化し、クエリの書き換えを防ぐ）</summary>
    public static string Quote(string value)
    {
        var cleaned = new string(value.Where(c => !char.IsControl(c)).ToArray());
        return "\"" + cleaned.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    static string Truncate(string s) => s.Length <= 200 ? s : s[..200] + "…";
}
