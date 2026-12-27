using HyprWin.Core;

namespace HyprWin.Tests;

public class FuzzyTests
{
    private static readonly string[] Apps = ["Notepad", "Notepad++", "Visual Studio Code", "Visual Studio 2026", "Character Map", "Google Chrome", "Paint", "PowerToys"];

    [Theory]
    [InlineData("note", "Notepad")]
    [InlineData("vsc", "Visual Studio Code")]
    [InlineData("chr", "Google Chrome")] // a word start beats letters scattered over "Character"
    [InlineData("charmap", "Character Map")]
    [InlineData("code", "Visual Studio Code")]
    [InlineData("toys", "PowerToys")]
    public void Finds_the_obvious_app_first(string query, string expected) =>
        Assert.Equal(expected, Apps.Where(a => Fuzzy.Score(query, a) is not null).MaxBy(a => Fuzzy.Score(query, a)));

    [Fact]
    public void Letters_must_occur_in_order() => Assert.Null(Fuzzy.Score("daptone", "Notepad"));
}
