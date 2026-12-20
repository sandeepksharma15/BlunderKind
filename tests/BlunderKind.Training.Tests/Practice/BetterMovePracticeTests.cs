using BlunderKind.Application;
using Xunit;

namespace BlunderKind.Training.Tests;

public sealed class BetterMovePracticeTests
{
    [Theory]
    [InlineData(40, true)]
    [InlineData(41, false)]
    [InlineData(-30, true)]
    public void IsComparable_CentipawnScores_UsesInclusiveTolerance(int loss, bool expected)
    {
        ComputerMoveCandidate recommended = new("e2e4", -50, null);
        ComputerMoveCandidate attempt = new("d2d4", -50 - loss, null);

        Assert.Equal(expected, BetterMovePractice.IsComparable(recommended, attempt));
    }

    [Theory]
    [InlineData(3, 5, true)]
    [InlineData(3, null, false)]
    [InlineData(null, -3, false)]
    [InlineData(null, 3, true)]
    [InlineData(-4, -3, false)]
    [InlineData(-4, -5, true)]
    [InlineData(-4, null, true)]
    public void IsComparable_MateScores_DoesNotTreatMateAsCentipawns(int? recommendedMate, int? attemptMate, bool expected)
    {
        ComputerMoveCandidate recommended = new("e2e4", 0, recommendedMate);
        ComputerMoveCandidate attempt = new("d2d4", 0, attemptMate);

        Assert.Equal(expected, BetterMovePractice.IsComparable(recommended, attempt));
    }
}
