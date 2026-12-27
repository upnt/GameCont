using GameCont.Models;

namespace GameCont.Tests;

public sealed class CoverTests
{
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
