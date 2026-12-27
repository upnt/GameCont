using System.Text.Json;
using System.Text.RegularExpressions;
using GameCont.Plugins;

namespace GameCont.Services.Plugins;

/// <summary>プラグインを読み込めない・入れられない理由。メッセージはそのまま画面に出す</summary>
public sealed class PluginException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>プラグインの説明書（plugin.json）。配布元の一覧の項目も同じ形で、Url と Sha256 が付く</summary>
public sealed partial record PluginManifest
{
    public const string FileName = "plugin.json";

    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Version { get; init; } = "";

    /// <summary>store / view / filter / metadata。一覧での見出しに使うだけで、できることは変わらない</summary>
    public string Category { get; init; } = "";
    public string Description { get; init; } = "";
    public string Author { get; init; } = "";

    /// <summary>ビルドしたときの <see cref="PluginApiInfo.Version"/></summary>
    public int ApiVersion { get; init; }

    /// <summary>プラグイン本体の DLL の名前</summary>
    public string Assembly { get; init; } = "";

    /// <summary>zip の場所（一覧の項目だけ）</summary>
    public string? Url { get; init; }

    /// <summary>zip の SHA-256（一覧の項目だけ）</summary>
    public string? Sha256 { get; init; }

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static T Parse<T>(string json) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Json) ?? throw new PluginException("プラグインの情報が空です。");
        }
        catch (JsonException ex)
        {
            throw new PluginException("プラグインの情報を読み取れません。", ex);
        }
    }

    /// <summary>項目がそろっているか確かめる。ID と DLL の名前はパスに使うので、フォルダーの外を指せない形に限る</summary>
    public void Validate()
    {
        if (!IdRegex().IsMatch(Id)) throw new PluginException($"プラグインの ID が正しくありません: {Id}");
        if (string.IsNullOrWhiteSpace(Name)) throw new PluginException($"{Id}: 名前がありません。");
        if (!System.Version.TryParse(Version, out _)) throw new PluginException($"{Name}: バージョンが正しくありません: {Version}");
        if (!Assembly.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(Assembly) != Assembly)
            throw new PluginException($"{Name}: DLL の名前が正しくありません: {Assembly}");
    }

    /// <summary>このアプリで動かない場合は、その理由。動くなら null</summary>
    public string? IncompatibleReason =>
        ApiVersion > PluginApiInfo.Version ? "使うには GameCont を更新してください"
        : ApiVersion < PluginApiInfo.MinVersion ? "このプラグインは古く、今の GameCont では動きません"
        : null;

    public bool IsNewerThan(PluginManifest other) =>
        System.Version.TryParse(Version, out var mine) && System.Version.TryParse(other.Version, out var theirs) && mine > theirs;

    [GeneratedRegex(@"\A[a-z0-9]+(-[a-z0-9]+)*\z")]
    private static partial Regex IdRegex();
}
