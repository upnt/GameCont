using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using GameCont.Models;
using GameCont.Plugins;
using GameCont.Services;
using GameCont.Services.Plugins;

namespace GameCont.Tests;

public sealed class PluginTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("gamecont-test-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    PluginManager NewManager()
    {
        var manager = new PluginManager(_dir);
        manager.LoadAll();
        return manager;
    }

    static string Manifest(string id = "sample", string version = "1.0.0", int apiVersion = PluginApiInfo.Version, string assembly = "SamplePluginA.dll") =>
        $$"""{"id":"{{id}}","name":"Test","version":"{{version}}","category":"store","apiVersion":{{apiVersion}},"assembly":"{{assembly}}"}""";

    /// <summary>plugin.json と、テスト用のプラグインの DLL から zip を作る</summary>
    static MemoryStream Zip(string manifest, string? dll = "SamplePluginA.dll", string? extra = null)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var writer = new StreamWriter(zip.CreateEntry("plugin.json").Open())) writer.Write(manifest);
            if (dll != null) zip.CreateEntryFromFile(Path.Combine(AppContext.BaseDirectory, dll), dll);
            if (extra != null) zip.CreateEntry(extra);
        }
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void Nothing_is_scanned_without_plugins()
    {
        var manager = NewManager();
        Assert.Empty(manager.Scanners);
        Assert.Empty(manager.Views);
        Assert.Null(manager.Metadata);
    }

    [Fact]
    public void Installed_plugin_works_immediately_and_after_restart()
    {
        var manager = NewManager();
        Assert.Null(manager.Install(Zip(Manifest())).Error);
        Assert.Equal("Sample A", Assert.Single(manager.Scanners).Platform);

        Assert.Equal("Sample A", Assert.Single(NewManager().Scanners).Platform);
    }

    [Fact]
    public void Uninstalled_plugin_is_gone()
    {
        var manager = NewManager();
        manager.Install(Zip(Manifest()));
        manager.Uninstall("sample");
        Assert.Empty(manager.Scanners);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_dir));

        // 同じものを入れ直したときは、起動し直さなくても使える
        Assert.False(manager.Install(Zip(Manifest())).NeedsRestart);
        Assert.Single(manager.Scanners);
    }

    [Fact]
    public void Update_takes_effect_after_restart()
    {
        var manager = NewManager();
        manager.Install(Zip(Manifest()));
        var updated = manager.Install(Zip(Manifest(version: "1.1.0", assembly: "SamplePluginB.dll"), "SamplePluginB.dll"));
        Assert.True(updated.NeedsRestart);
        Assert.Equal("1.1.0", Assert.Single(manager.Installed).Manifest.Version);
        Assert.Equal("Sample A", Assert.Single(manager.Scanners).Platform);

        Assert.Equal("Sample B", Assert.Single(NewManager().Scanners).Platform);
    }

    public static TheoryData<string, string?> BadPackages => new()
    {
        { Manifest(id: "../evil"), "SamplePluginA.dll" },
        { Manifest(assembly: "../SamplePluginA.dll"), "SamplePluginA.dll" },
        { Manifest(version: "new"), "SamplePluginA.dll" },
        { Manifest(apiVersion: PluginApiInfo.Version + 1), "SamplePluginA.dll" },
        { Manifest(), null },
        { "{", "SamplePluginA.dll" },
    };

    [Theory]
    [MemberData(nameof(BadPackages))]
    public void Bad_package_is_rejected_and_current_plugin_is_kept(string manifest, string? dll)
    {
        var manager = NewManager();
        manager.Install(Zip(Manifest()));
        Assert.Throws<PluginException>(() => manager.Install(Zip(manifest, dll)));
        Assert.Single(manager.Scanners);
        Assert.Equal("sample", Path.GetFileName(Assert.Single(Directory.EnumerateFileSystemEntries(_dir))));
    }

    [Fact]
    public void Package_cannot_write_outside_its_folder()
    {
        var manager = new PluginManager(Path.Combine(_dir, "plugins"));
        Assert.ThrowsAny<Exception>(() => manager.Install(Zip(Manifest(), extra: "../../escaped.txt")));
        Assert.False(File.Exists(Path.Combine(_dir, "escaped.txt")));
        Assert.Empty(manager.Installed);
    }

    [Fact]
    public void File_that_is_not_a_zip_is_rejected() =>
        Assert.Throws<PluginException>(() => NewManager().Install(new MemoryStream("not a zip"u8.ToArray())));

    [Fact]
    public void Broken_plugin_does_not_stop_the_others()
    {
        NewManager().Install(Zip(Manifest()));
        Directory.CreateDirectory(Path.Combine(_dir, "broken"));
        File.WriteAllText(Path.Combine(_dir, "broken", "plugin.json"), "{");
        Directory.CreateDirectory(Path.Combine(_dir, "bad-dll"));
        File.WriteAllText(Path.Combine(_dir, "bad-dll", "plugin.json"), Manifest(id: "bad-dll", assembly: "x.dll"));
        File.WriteAllText(Path.Combine(_dir, "bad-dll", "x.dll"), "not a dll");

        var manager = NewManager();
        Assert.Single(manager.Scanners);
        Assert.Equal(["bad-dll", "broken"], manager.Installed.Where(p => p.Error != null).Select(p => p.Manifest.Id));
    }

    [Fact]
    public void Games_stay_deletable_when_their_plugin_is_gone()
    {
        var manager = NewManager();
        var library = new LibraryService(manager);
        var game = new Game { Id = "sample:1", Platform = "Sample A" };
        Assert.False(library.IsScanned(game));
        manager.Install(Zip(Manifest()));
        Assert.True(library.IsScanned(game));
        Assert.False(library.IsScanned(new Game { Platform = "Sample A", IsManual = true }));
    }

    // ---- 配布元の一覧 ----

    sealed class FakeServer(Dictionary<string, byte[]> files) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(files.TryGetValue(request.RequestUri!.ToString(), out var bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }

    static PluginCatalog NewCatalog(string url, string sha256, byte[] zip) => new(new Uri("https://example.com/plugins.json"), new FakeServer(new()
    {
        ["https://example.com/plugins.json"] = Encoding.UTF8.GetBytes(
            $$"""{"plugins":[{"id":"../bad"},{{Manifest()[..^1]}},"url":"{{url}}","sha256":"{{sha256}}"}]}"""),
        ["https://example.com/sample.zip"] = zip,
    }));

    [Theory]
    [InlineData("sample.zip")]
    [InlineData("https://example.com/sample.zip")]
    public async Task Plugin_can_be_installed_from_the_catalog(string url)
    {
        var zip = Zip(Manifest()).ToArray();
        var catalog = NewCatalog(url, Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant(), zip);
        var entry = Assert.Single(await catalog.FetchAsync());
        var manager = NewManager();
        manager.Install(new MemoryStream(await catalog.DownloadAsync(entry)), entry);
        Assert.Single(manager.Scanners);
    }

    [Theory]
    [InlineData("sample.zip")] // ハッシュが違う
    [InlineData("missing.zip")]
    [InlineData("http://example.com/sample.zip")]
    [InlineData("file:///C:/Windows/win.ini")]
    public async Task Suspicious_download_is_rejected(string url)
    {
        var catalog = NewCatalog(url, new string('0', 64), [1, 2, 3]);
        var entry = Assert.Single(await catalog.FetchAsync());
        await Assert.ThrowsAsync<PluginException>(() => catalog.DownloadAsync(entry));
    }

    [Fact]
    public void Package_must_match_the_catalog_entry()
    {
        var entry = PluginManifest.Parse<PluginManifest>(Manifest(version: "2.0.0"));
        Assert.Throws<PluginException>(() => NewManager().Install(Zip(Manifest()), entry));
    }

    [Fact]
    public async Task Missing_catalog_is_reported()
    {
        var catalog = new PluginCatalog(new Uri("https://example.com/none.json"), new FakeServer([]));
        await Assert.ThrowsAsync<PluginException>(() => catalog.FetchAsync());
    }

    /// <summary>作者が使うパッケージの設定が、アプリの約束の番号とずれていないこと</summary>
    [Fact]
    public void Package_uses_the_same_api_version()
    {
        var api = Path.Combine(Path.GetDirectoryName(SourcePath())!, "..", "..", "PluginApi");
        Assert.Contains($"<GameContPluginApiVersion>{PluginApiInfo.Version}</GameContPluginApiVersion>",
            File.ReadAllText(Path.Combine(api, "build", "GameCont.PluginApi.targets")));
        Assert.Contains($"<PackageVersion>{PluginApiInfo.Version}.", File.ReadAllText(Path.Combine(api, "GameCont.PluginApi.csproj")));
    }

    static string SourcePath([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
}
