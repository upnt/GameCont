using System.Reflection;
using System.Runtime.Loader;

namespace GameCont.Services.Plugins;

/// <summary>
/// プラグイン 1 つ分の読み込み先。プラグインどうしで同じ名前の DLL の版が違っても混ざらない。
/// ファイルを開いたままにしないよう、DLL は先にすべてメモリへ読む（入れ替えや削除をすぐにできる）。
/// </summary>
sealed class PluginLoadContext : AssemblyLoadContext
{
    readonly Dictionary<string, byte[]> _files;

    public PluginLoadContext(string id, string directory) : base("plugin:" + id)
    {
        _files = Directory.EnumerateFiles(directory, "*.dll")
            .ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
    }

    public Assembly LoadMain(string fileName) =>
        Load(Path.GetFileNameWithoutExtension(fileName)) ?? throw new PluginException($"{fileName} がありません。");

    protected override Assembly? Load(AssemblyName name)
    {
        // PluginApi は必ずアプリのものを使う（別の写しを読むと、同じ名前でも違う型になる）
        var shared = typeof(GameCont.Plugins.IGameScanner).Assembly;
        if (name.Name == shared.GetName().Name) return shared;
        return name.Name != null ? Load(name.Name) : null; // 無ければ .NET のものを使う
    }

    Assembly? Load(string name)
    {
        if (Assemblies.FirstOrDefault(a => string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase)) is { } loaded) return loaded;
        return _files.TryGetValue(name, out var bytes) ? LoadFromStream(new MemoryStream(bytes)) : null;
    }
}
