using System.IO;
using System.Text;
using System.Text.Json;
using GameCont.Models;
using GameCont.Services.Igdb;
using GameCont.Services.Scanners;

namespace GameCont.Tests;

public sealed class CoverTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("gamecont-test-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Theory]
    [InlineData("library_header_japanese.jpg", "library_600x900.jpg", "library_header_japanese.jpg", "library_hero.jpg")]
    [InlineData("header.jpg", "library_hero.jpg", "header.jpg", "library_capsule.jpg")]
    [InlineData("library_hero.jpg", "library_hero_blur.jpg", "library_hero.jpg", "library_600x900.jpg")]
    [InlineData(null, "library_hero_blur.jpg", "logo.png", "0123abcd.jpg")]
    public void Steam_prefers_wide_images(string? expected, params string[] files)
    {
        foreach (var file in files)
        {
            var sub = Directory.CreateDirectory(Path.Combine(_dir, Path.GetFileNameWithoutExtension(file)));
            File.WriteAllText(Path.Combine(sub.FullName, file), "");
        }
        Assert.Equal(expected, Path.GetFileName(SteamScanner.FindCachedCover(_dir)));
    }

    [Fact]
    public void Steam_without_cache_has_no_local_cover() =>
        Assert.Null(SteamScanner.FindCachedCover(Path.Combine(_dir, "missing")));

    [Fact]
    public void Epic_covers_are_read_from_the_catalog()
    {
        var file = Path.Combine(_dir, "catcache.bin");
        File.WriteAllText(file, Convert.ToBase64String(Encoding.UTF8.GetBytes("""
            [
              {"id":"a","keyImages":[
                {"type":"DieselGameBoxTall","url":"https://cdn1.epicgames.com/tall.jpg"},
                {"type":"DieselGameBox","url":"https://cdn1.epicgames.com/wide.jpg"}]},
              {"id":"b","keyImages":[{"type":"DieselGameBox","url":"http://example.com/insecure.jpg"}]},
              {"id":"c"}
            ]
            """)));
        var covers = EpicScanner.ReadCovers(file);
        Assert.Equal("https://cdn1.epicgames.com/wide.jpg?w=640&h=360&resize=1", Assert.Single(covers).Value);
    }

    [Fact]
    public void Broken_epic_catalog_is_ignored()
    {
        var file = Path.Combine(_dir, "catcache.bin");
        File.WriteAllText(file, "not base64!");
        Assert.Empty(EpicScanner.ReadCovers(file));
    }

    [Theory]
    [InlineData("""{"cover":{"image_id":"co1"},"artworks":[{"image_id":"ar1"}]}""", "https://images.igdb.com/igdb/image/upload/t_screenshot_med/ar1.jpg")]
    [InlineData("""{"cover":{"image_id":"co1"}}""", "https://images.igdb.com/igdb/image/upload/t_cover_big/co1.jpg")]
    [InlineData("""{"cover":{"image_id":"../x"}}""", null)]
    [InlineData("{}", null)]
    public void Igdb_image_url(string json, string? expected) =>
        Assert.Equal(expected, IgdbTagService.CoverUrlOf(JsonDocument.Parse(json).RootElement));

    [Fact]
    public void Igdb_image_is_the_last_choice()
    {
        var game = new Game { Igdb = new IgdbInfo { CoverUrl = "igdb" } };
        Assert.Equal("igdb", game.DisplayCover);
        game.CoverUrl = "store";
        Assert.Equal("store", game.DisplayCover);
        game.CustomCover = "custom";
        Assert.Equal("custom", game.DisplayCover);
    }
}
