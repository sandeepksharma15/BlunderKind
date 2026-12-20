using BlunderKind.Domain;

namespace BlunderKind.Application;

public sealed record PersonalPuzzle(Guid Id, Guid GameId, int Ply, ChessPosition Position,
    string[] Solution, ReviewMotif Motif, int Loss)
{
    private const int MinimumLoss = 180;
    private const int MinimumCandidateGap = 120;

    public static IEnumerable<PersonalPuzzle> FromReview(ChessGameSave game, GameReview review)
    {
        if (game.Outcome is null || game.Settings.EngineMatch is not null || !review.Matches(game) || review.Version != GameReview.CurrentVersion)
            yield break;

        foreach (ReviewMistake mistake in review.Mistakes)
        {
            if (mistake.Before.SideToMove != game.Settings.PlayerColor
                || review.Analysis[mistake.Ply - 1] is not { CentipawnLoss: >= MinimumLoss } move
                || move.Best.MateIn is not null || move.Alternative is not { MateIn: null } alternative
                || (long)move.Best.Centipawns - alternative.Centipawns < MinimumCandidateGap
                || move.Best.Continuation is not { Count: > 0 } line || line[0] != mistake.Better)
            {
                continue;
            }

            string[] solution = line.Count >= 3 ? [line[0], line[1], line[2]] : [line[0]];
            yield return new(Guid.NewGuid(), game.Id, mistake.Ply, mistake.Before, solution, move.Motif, move.CentipawnLoss.Value);
        }
    }
}

public sealed record PersonalPuzzleReview(PersonalPuzzle Puzzle, SpacedReviewSchedule Schedule, int Revision);
