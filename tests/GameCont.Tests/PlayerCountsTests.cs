using GameCont.Models;

namespace GameCont.Tests;

public class PlayerCountsTests
{
    [Theory]
    [InlineData("1 or 4", "1, 4")]
    [InlineData("1人か4人", "1, 4")]
    [InlineData("２〜４人", "2-4")]
    [InlineData("8人以上", "8+")]
    [InlineData("8+, 2-4, 1", "1, 2-4, 8+")]
    public void Lenient_input_is_normalized(string input, string expected) =>
        Assert.Equal(expected, PlayerCounts.Format(PlayerCounts.Parse(input)!));

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("4-2")]
    [InlineData("たくさん")]
    public void Unreadable_input_is_rejected(string input) => Assert.Null(PlayerCounts.Parse(input));
}
