using System.Net;
using System.Net.Http;
using System.Security.Cryptography;

namespace GameCont.Services.Plugins;

/// <summary>配布元の一覧（plugins.json）を読み、プラグインをダウンロードする</summary>
public sealed class PluginCatalog(Uri source, HttpMessageHandler? handler = null)
{
    /// <summary>一覧の場所。upnt/GameCont-plugins に入ったものが GitHub Pages で公開される</summary>
    const string OfficialSource = "https://upnt.github.io/GameCont-plugins/plugins.json";

    readonly HttpClient _http = new(handler ?? new HttpClientHandler())
    {
        Timeout = TimeSpan.FromSeconds(60),
        MaxResponseContentBufferSize = 64 * 1024 * 1024,
    };

    sealed record CatalogFile(List<PluginManifest>? Plugins);

    /// <summary>公式の一覧。開発中は、環境変数 GAMECONT_PLUGIN_CATALOG で手元の plugins.json に変えられる</summary>
    public static PluginCatalog Default { get; } = new(new Uri(
        Environment.GetEnvironmentVariable("GAMECONT_PLUGIN_CATALOG") is { Length: > 0 } path ? path : OfficialSource));

    /// <summary>配布されているプラグインの一覧。書き方のおかしい項目は飛ばす</summary>
    public async Task<IReadOnlyList<PluginManifest>> FetchAsync(CancellationToken ct = default)
    {
        var json = System.Text.Encoding.UTF8.GetString(await ReadAsync(source, ct)).TrimStart('\uFEFF');
        return (PluginManifest.Parse<CatalogFile>(json).Plugins ?? []).Where(IsValid).ToList();
    }

    /// <summary>zip をダウンロードし、一覧にある SHA-256 と同じか確かめて返す</summary>
    public async Task<byte[]> DownloadAsync(PluginManifest plugin, CancellationToken ct = default)
    {
        var bytes = await ReadAsync(new Uri(source, plugin.Url), ct);
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), plugin.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new PluginException($"{plugin.Name}: ダウンロードしたファイルが壊れているか、書き換えられています。もう一度お試しください。");
        return bytes;
    }

    static bool IsValid(PluginManifest plugin)
    {
        try { plugin.Validate(); }
        catch (PluginException) { return false; }
        return plugin.Url != null && plugin.Sha256 != null && Uri.TryCreate(plugin.Url, UriKind.RelativeOrAbsolute, out _);
    }

    async Task<byte[]> ReadAsync(Uri uri, CancellationToken ct)
    {
        try
        {
            // PC のファイルを読むのは、一覧そのものが PC にあるときだけ
            if (uri.IsFile && source.IsFile) return await File.ReadAllBytesAsync(uri.LocalPath, ct);
            if (uri.Scheme != Uri.UriSchemeHttps) throw new PluginException("https 以外の場所からはダウンロードできません。");
            return await _http.GetByteArrayAsync(uri, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new PluginException(ex.StatusCode == HttpStatusCode.NotFound
                ? "配布元にファイルが見つかりませんでした。"
                : "配布元に接続できませんでした: " + ex.Message, ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new PluginException("配布元からの応答がありませんでした。", ex);
        }
        catch (IOException ex)
        {
            throw new PluginException("ファイルを読めませんでした: " + ex.Message, ex);
        }
    }
}
