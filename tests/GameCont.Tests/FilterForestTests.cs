using System.Text.Json;
using GameCont.Models;

namespace GameCont.Tests;

public class FilterForestTests
{
    static Tag Tag(string name) => new(TagKind.Manual, name);

    static FilterSet Filter(string name, string tag, params FilterSet[] children) => new()
    {
        Name = name,
        Conditions = [new FilterCondition { Tags = [Tag(tag)] }],
        Children = [.. children],
    };

    static FilterSet Tree(string name, params FilterSet[] children) => new() { Name = name, Children = [.. children] };

    static Game Game(string name, params string[] tags) =>
        new() { Id = name, Name = name, AddedTags = tags.Select(Tag).ToList() };

    static string[] Names(TreeItem item) => item.Games.Select(g => g.Name).Order().ToArray();

    [Fact]
    public void Game_appears_in_every_matching_sibling_and_only_unmatched_go_to_other()
    {
        var forest = new FilterForest { Trees = [Tree("T", Filter("A", "a"), Filter("B", "b"))] };

        var items = forest.Build([Game("both", "a", "b"), Game("onlyA", "a"), Game("none")])[0].Children;

        Assert.Equal(["both", "onlyA"], Names(items[0]));
        Assert.Equal(["both"], Names(items[1]));
        Assert.True(items[2].IsOther);
        Assert.Equal(["none"], Names(items[2]));
    }

    [Fact]
    public void Child_narrows_the_result_of_its_parent()
    {
        var forest = new FilterForest { Trees = [Tree("T", Filter("A", "a", Filter("AB", "b")))] };

        var a = forest.Build([Game("both", "a", "b"), Game("onlyA", "a"), Game("onlyB", "b")])[0].Children[0];

        Assert.Equal(["both"], Names(a.Children[0]));
        Assert.Equal(["onlyA"], Names(a.Children[1]));
    }

    [Fact]
    public void Hidden_games_appear_only_where_the_hidden_tag_is_included()
    {
        var hiddenSet = new FilterSet { Name = "H", Conditions = [new FilterCondition { Tags = [TagInfo.Hidden] }] };
        var forest = new FilterForest { Trees = [Tree("T", Filter("A", "a"), hiddenSet)] };
        var game = Game("hidden", "a");
        game.IsHidden = true;

        var tree = forest.Build([game])[0];

        Assert.Empty(tree.Games);
        Assert.Empty(tree.Children[0].Games);
        Assert.Equal(["hidden"], Names(tree.Children[1]));
        Assert.Empty(tree.Children[2].Games);
    }

    [Fact]
    public void Trees_are_independent()
    {
        var forest = new FilterForest { Trees = [Tree("T", Filter("A", "a")), Tree("U", Filter("B", "b"))] };

        var trees = forest.Build([Game("a", "a"), Game("b", "b")]);

        Assert.Equal(["b"], Names(trees[0].Children[1]));
        Assert.Equal(["a"], Names(trees[1].Children[1]));
    }

    [Fact]
    public void Legacy_single_tree_file_is_carried_over()
    {
        const string json = """
            { "Nodes": [ { "Id": "x", "Name": "ソロ", "Conditions": [ { "Tag": { "Kind": "Manual", "Name": "a" }, "Exclude": true } ] } ],
              "Other": { "Id": "y", "Name": "マルチ" } }
            """;

        var tree = Assert.Single(JsonSerializer.Deserialize<FilterForest>(json)!.Trees);

        Assert.Equal("ツリー 1", tree.Name);
        Assert.Equal("マルチ", tree.Other!.Name);
        var condition = Assert.Single(Assert.Single(tree.Children).Conditions);
        Assert.Equal(ConditionOperator.None, condition.Operator);
        Assert.Equal([Tag("a")], condition.Tags);
    }

    [Fact]
    public void Saved_format_round_trips()
    {
        var forest = new FilterForest { Trees = [Tree("T", Filter("A", "a", Filter("AB", "b"))), Tree("U")] };
        forest.Build([]); // 「その他」を作らせる

        var json = JsonSerializer.Serialize(forest);

        Assert.Equal(json, JsonSerializer.Serialize(JsonSerializer.Deserialize<FilterForest>(json)));
        Assert.DoesNotContain("\"Nodes\"", json);
    }
}
