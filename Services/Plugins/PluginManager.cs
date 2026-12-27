using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using GameCont.Models;
using GameCont.Plugins;

namespace GameCont.Services.Plugins;

/// <summary>入っているプラグイン 1 つ</summary>
public sealed class InstalledPlugin
{
    public required PluginManifest Manifest { get; init; }

    /// <summary>プラグインが提供する機能（<see cref="IGameScanner"/>、<see cref="IGameView"/> など）</summary>
    public IReadOnlyList<object> Features { get; init; } = [];

    /// <summary>読み込めなかった理由。問題なければ null</summary>
    public string? Error { get; init; }

    /// <summary>更新したが、アプリを起動し直すまで古いほうが動いている</summary>
    public bool NeedsRestart { get; init; }
}

/// <summary>プラグインの読み込み、インストール、削除。1 つにつき 1 フォルダーで、フォルダー名は ID</summary>
public sealed class PluginManager(string directory)
{
    /// <summary>展開後の大きさの上限（zip 爆弾でディスクを埋められないようにする）</summary>
    const long MaxExtractedBytes = 200L * 1024 * 1024;

    static readonly Type[] FeatureTypes = [typeof(IGameScanner), typeof(IGameView), typeof(IGameFilter), typeof(IMetadataProvider), typeof(IPluginSettings)];

    readonly List<InstalledPlugin> _installed = [];

    /// <summary>起動してから読み込んだもの。一度読み込んだ DLL は、アプリを終わるまで入れ替えられない</summary>
    readonly Dictionary<string, (string Hash, IReadOnlyList<object> Features)> _loaded = [];

    public IReadOnlyList<InstalledPlugin> Installed => _installed;

    public IEnumerable<IGameScanner> Scanners => Features<IGameScanner>();

    /// <summary>ビューと、選んだビューを覚えておくためのキー</summary>
    public IEnumerable<(string Key, IGameView View)> Views =>
        _installed.SelectMany(p => p.Features.OfType<IGameView>().Select(v => ($"{p.Manifest.Id}/{v.Id}", v)));

    public IEnumerable<IGameFilter> Filters => Features<IGameFilter>();

    public IMetadataProvider? Metadata => Features<IMetadataProvider>().FirstOrDefault();

    IEnumerable<T> Features<T>() => _installed.SelectMany(p => p.Features.OfType<T>());

    /// <summary>入っているプラグインをすべて読み込む。壊れたものがあっても、ほかは使えるようにする</summary>
    public void LoadAll()
    {
        _installed.Clear();
        if (!Directory.Exists(directory)) return;
        foreach (var dir in Directory.EnumerateDirectories(directory).Order(StringComparer.Ordinal).ToList())
        {
            var name = Path.GetFileName(dir);
            if (name.StartsWith('.'))
            {
                TryDelete(dir); // インストールの途中で終わった残り
                continue;
            }
            try
            {
                var manifest = ReadManifest(dir);
                if (manifest.Id != name) throw new PluginException($"フォルダーの名前と ID（{manifest.Id}）が違います。");
                _installed.Add(Activate(manifest, dir));
            }
            catch (Exception ex)
            {
                _installed.Add(new InstalledPlugin { Manifest = new PluginManifest { Id = name, Name = name }, Error = ex.Message });
            }
        }
    }

    /// <summary>zip からインストールする。すでに入っていれば置き換える</summary>
    /// <param name="zip">プラグインの zip。直下に plugin.json がある</param>
    /// <param name="expected">一覧の項目から入れるときは、その項目。中身が違えば入れない</param>
    public InstalledPlugin Install(Stream zip, PluginManifest? expected = null)
    {
        Directory.CreateDirectory(directory);
        // 途中で失敗しても今のプラグインが残るよう、別の場所に展開して確かめてから置き換える
        var staging = Path.Combine(directory, ".staging-" + Guid.NewGuid().ToString("N"));
        var old = staging + "-old";
        try
        {
            Extract(zip, staging);
            var manifest = ReadManifest(staging);
            if (expected != null && (manifest.Id != expected.Id || manifest.Version != expected.Version))
                throw new PluginException("ダウンロードしたプラグインが、一覧の内容と違います。");
            if (manifest.IncompatibleReason is { } reason) throw new PluginException($"{manifest.Name}: {reason}。");
            if (!File.Exists(Path.Combine(staging, manifest.Assembly))) throw new PluginException($"{manifest.Assembly} がありません。");

            var target = Path.Combine(directory, manifest.Id);
            var replaced = Directory.Exists(target);
            if (replaced) Directory.Move(target, old);
            try
            {
                Directory.Move(staging, target);
            }
            catch
            {
                if (replaced) Directory.Move(old, target);
                throw;
            }

            var installed = Activate(manifest, target);
            var index = _installed.FindIndex(p => p.Manifest.Id == manifest.Id);
            if (index >= 0) _installed[index] = installed;
            else _installed.Add(installed);
            _installed.Sort((x, y) => string.CompareOrdinal(x.Manifest.Id, y.Manifest.Id)); // 起動し直したときと同じ並びにする
            return installed;
        }
        catch (InvalidDataException ex)
        {
            throw new PluginException("プラグインの zip ファイルではないか、壊れています。", ex);
        }
        finally
        {
            TryDelete(staging);
            TryDelete(old);
        }
    }

    public void Uninstall(string id)
    {
        if (_installed.Find(p => p.Manifest.Id == id) is not { } plugin) return;
        // 途中で失敗すると中身の欠けたフォルダーが残るので、次の起動で片付く名前に変えてから消す
        var target = Path.Combine(directory, id);
        if (Directory.Exists(target))
        {
            var trash = Path.Combine(directory, ".staging-" + Guid.NewGuid().ToString("N"));
            Directory.Move(target, trash);
            TryDelete(trash);
        }
        _installed.Remove(plugin);
    }

    static PluginManifest ReadManifest(string dir)
    {
        var path = Path.Combine(dir, PluginManifest.FileName);
        if (!File.Exists(path)) throw new PluginException($"{PluginManifest.FileName} がありません。");
        var manifest = PluginManifest.Parse<PluginManifest>(File.ReadAllText(path));
        manifest.Validate();
        return manifest;
    }

    static void Extract(Stream zip, string target)
    {
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read);
        if (archive.Entries.Sum(e => e.Length) > MaxExtractedBytes) throw new PluginException("プラグインが大きすぎます。");
        archive.ExtractToDirectory(target); // 展開先の外を指す項目があれば例外になる
    }

    InstalledPlugin Activate(PluginManifest manifest, string dir)
    {
        if (manifest.IncompatibleReason is { } reason) return new InstalledPlugin { Manifest = manifest, Error = reason };

        var hash = HashOf(dir);
        if (_loaded.TryGetValue(manifest.Id, out var loaded))
            return new InstalledPlugin { Manifest = manifest, Features = loaded.Features, NeedsRestart = loaded.Hash != hash };

        IReadOnlyList<object> features = [];
        string? error = null;
        try
        {
            features = CreateFeatures(new PluginLoadContext(manifest.Id, dir).LoadMain(manifest.Assembly));
            foreach (var scanner in features.OfType<IGameScanner>())
                if (scanner.Color is { } color) PlatformInfo.SetColor(scanner.Platform, color);
            if (features.Count == 0) error = "GameCont のプラグインとして使えるクラスがありません";
        }
        catch (Exception ex)
        {
            features = [];
            error = "読み込めませんでした: " + ((ex as TargetInvocationException)?.InnerException ?? ex).Message;
        }
        _loaded[manifest.Id] = (hash, features);
        return new InstalledPlugin { Manifest = manifest, Features = features, Error = error };
    }

    static List<object> CreateFeatures(Assembly assembly) =>
        assembly.GetExportedTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.GetConstructor(Type.EmptyTypes) != null
                        && FeatureTypes.Any(f => f.IsAssignableFrom(t)))
            .Select(t => Activator.CreateInstance(t)!)
            .ToList();

    /// <summary>DLL の中身が変わったかを見分けるための値</summary>
    static string HashOf(string dir)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in Directory.EnumerateFiles(dir, "*.dll").Order(StringComparer.Ordinal))
            hash.AppendData(SHA256.HashData(File.ReadAllBytes(file)));
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    static void TryDelete(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // 次の起動で消す
    }
}
