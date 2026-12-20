using BlunderKind.Domain;

namespace BlunderKind.Application;

public enum ReviewGamePhase
{
    Opening,
    Middlegame,
    Endgame
}

public readonly record struct ReviewWeaknessKey(ReviewGamePhase? Phase, ReviewMotif? Motif)
{
    public bool Matches(PersonalPuzzle puzzle)
        => (Phase is null || Phase == ReviewWeaknesses.PhaseOf(puzzle.Position))
            && (Motif is null || Motif == puzzle.Motif);
}

public sealed record ReviewWeakness(ReviewWeaknessKey Key, int Count, long TotalLoss, int ScoredCount)
{
    public double? AverageLoss => ScoredCount > 0 ? (double)TotalLoss / ScoredCount : null;
}

public sealed class ReviewWeaknesses
{
    private readonly Dictionary<ReviewWeaknessKey, ReviewWeakness> _counts = [];

    public IReadOnlyList<ReviewWeakness> Summarize() => [.. _counts.Values.OrderByDescending(item => item.TotalLoss)
        .ThenByDescending(item => item.Count).ThenBy(item => item.Key.Phase is null)
        .ThenBy(item => item.Key.Phase).ThenBy(item => item.Key.Motif)];

    public void Add(ChessGameSave game, GameReview review)
    {
        if (game.Outcome is null || game.Settings.EngineMatch is not null
            || review.Version != GameReview.CurrentVersion || !review.Matches(game))
            return;

        for (int index = 0; index < review.Analysis.Length; index++)
        {
            ChessPosition position = review.Positions[index];
            if (position.SideToMove != game.Settings.PlayerColor
                || review.Analysis[index] is not { Grade: >= ReviewMoveGrade.Inaccuracy } move)
                continue;

            Add(new(PhaseOf(position), null), move.CentipawnLoss);
            if (move.Motif != ReviewMotif.None)
                Add(new(null, move.Motif), move.CentipawnLoss);
        }
    }

    public static ReviewGamePhase PhaseOf(ChessPosition position)
    {
        int pieces = 0;
        foreach (char square in position.Fen.AsSpan())
        {
            if (square == ' ')
                break;

            if (square is 'N' or 'B' or 'R' or 'Q' or 'K' or 'n' or 'b' or 'r' or 'q' or 'k')
                pieces++;
        }

        return pieces <= 10 ? ReviewGamePhase.Endgame
            : position.FullmoveNumber <= 12 ? ReviewGamePhase.Opening : ReviewGamePhase.Middlegame;
    }

    private void Add(ReviewWeaknessKey key, int? loss)
    {
        ReviewWeakness previous = _counts.GetValueOrDefault(key) ?? new(key, 0, 0, 0);
        _counts[key] = new(key, previous.Count + 1, previous.TotalLoss + (loss ?? 0),
            previous.ScoredCount + (loss.HasValue ? 1 : 0));
    }
}
