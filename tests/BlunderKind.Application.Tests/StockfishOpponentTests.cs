using BlunderKind.Application;
using Xunit;

namespace BlunderKind.Application.Tests;

public sealed class StockfishOpponentTests
{
    [Fact]
    public void All_ContainsOneOpponentPerEstimatedEloStep()
    {
        int[] expectedRatings = [.. Enumerable.Range(10, 35).Select(step => step * 50)];

        Assert.Equal(expectedRatings, StockfishOpponent.All.Select(opponent => opponent.EstimatedElo));
        Assert.Equal(expectedRatings.Length, StockfishOpponent.All.Select(opponent => opponent.Id).Distinct().Count());
        Assert.All(StockfishOpponent.All, opponent => Assert.Same(opponent, StockfishOpponent.Find(opponent.Id)));
    }

    [Fact]
    public void All_EmbeddedRosterRetainsLegacySkillAndOptionalLabels()
    {
        Assert.Equal(0, StockfishOpponent.Find("mira-moss")?.LegacySkillLevel);
        Assert.Equal("Under 800", StockfishOpponent.Find("mira-moss")?.SuggestedElo);
        Assert.Null(StockfishOpponent.Find("elara-reed")?.LegacySkillLevel);
        Assert.Equal("", StockfishOpponent.Find("elara-reed")?.SuggestedElo);
        Assert.Equal(20, StockfishOpponent.Find("lady-vesper")?.LegacySkillLevel);
    }

    [Theory]
    [InlineData("mira-moss", 3, 16, 450, 350)]
    [InlineData("pippin-thimble", 5, 10, 235, 150)]
    [InlineData("rafe-ember", 7, 8, 130, 80)]
    [InlineData("calder-slate", 9, 5, 65, 22)]
    [InlineData("iona-flint", 11, 4, 42, 10)]
    [InlineData("lady-vesper", 13, 3, 20, 5)]
    public void Find_ExistingSaveIds_RetainSearchSettings(string id, int depth, int candidates, int tolerance, int variation)
    {
        StockfishOpponent opponent = Assert.IsType<StockfishOpponent>(StockfishOpponent.Find(id));

        Assert.Equal((depth, candidates, tolerance, variation), (opponent.Depth, opponent.CandidateCount, opponent.ScoreTolerance, opponent.Variation));
    }
}
