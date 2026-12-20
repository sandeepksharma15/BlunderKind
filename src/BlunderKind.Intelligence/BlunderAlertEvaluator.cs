using BlunderKind.Application;

namespace BlunderKind.Intelligence;

public enum BlunderAlertKind
{
    LargeEvaluationDrop,
    AllowsForcedMate
}

public static class BlunderAlertEvaluator
{
    public static async Task<BlunderAlertKind?> EvaluateAsync(FindComputerCandidates analyze,
        IReadOnlyList<string> moves, CancellationToken cancellationToken, int minimumLoss = 200)
    {
        const int depth = 11;
        string playedMove = moves[^1];
        ComputerMoveCandidates before = await analyze([.. moves.Take(moves.Count - 1)], depth, 1, cancellationToken)
            .ConfigureAwait(false);
        if (before.BestMove == playedMove || BestScore(before) is not { } best || best.MateIn is <= 0)
            return null;

        // The second search scores the opponent's turn. Compare both scores from the mover's perspective.
        ComputerMoveCandidates after = await analyze(moves, depth - 1, 1, cancellationToken).ConfigureAwait(false);
        if (BestScore(after) is not { } reply)
            return null;

        if (reply.MateIn is > 0)
            return BlunderAlertKind.AllowsForcedMate;

        return best.MateIn is null && reply.MateIn is null && (long)best.Centipawns + reply.Centipawns >= minimumLoss
            ? BlunderAlertKind.LargeEvaluationDrop
            : null;
    }

    private static ComputerMoveCandidate? BestScore(ComputerMoveCandidates position)
        => position.Candidates.FirstOrDefault(candidate => candidate.Move == position.BestMove);
}
