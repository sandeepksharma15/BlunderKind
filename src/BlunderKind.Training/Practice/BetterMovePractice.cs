using BlunderKind.Application;

namespace BlunderKind.Training;

public static class BetterMovePractice
{
    public const int MaximumLoss = 40;

    public static bool IsComparable(ComputerMoveCandidate recommendation, ComputerMoveCandidate attempt)
    {
        if (recommendation.Move == attempt.Move)
            return true;

        if (recommendation.MateIn is > 0)
            return attempt.MateIn is > 0;

        if (recommendation.MateIn is < 0)
            return attempt.MateIn is null or > 0 || attempt.MateIn <= recommendation.MateIn;

        return attempt.MateIn is > 0
            || (attempt.MateIn is null && (long)recommendation.Centipawns - attempt.Centipawns <= MaximumLoss);
    }
}
