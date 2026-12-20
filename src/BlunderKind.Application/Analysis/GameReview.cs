using BlunderKind.Domain;

namespace BlunderKind.Application;

public sealed record ReviewMistake(int Ply, ChessPosition Before, ChessPosition PlayedPosition, ChessPosition BetterPosition,
    string Played, string Better, string PlayedNotation, string BetterNotation, string Reason);

public sealed record GameReview(int Version, string[] Moves, string[] Notation, ChessPosition[] Positions, ReviewMistake[] Mistakes)
{
    public const int CurrentVersion = 2;
    public const int DefaultDepth = 11;
    public const int MinimumDepth = 8;
    public const int MaximumDepth = 16;
    public const int MaximumNoteLength = 2000;

    public int Depth { get; init; }

    public ReviewMoveAnalysis?[] Analysis { get; init; } = [];

    public bool Matches(ChessGameSave game)
        => (Version == 1 || (Version == CurrentVersion && Analysis?.Length == Moves?.Length)) && Moves is not null && Notation is not null && Positions is not null && Mistakes is not null
            && Moves.SequenceEqual(game.Moves, StringComparer.Ordinal)
            && Notation.Length == Moves.Length && Positions.Length == Moves.Length + 1
            && (game.Settings.StartingFen is null || Positions[0].Fen == game.Settings.StartingFen)
            && Mistakes.All(mistake => mistake.Ply > 0 && mistake.Ply <= Moves.Length && Moves[mistake.Ply - 1] == mistake.Played);
}

public sealed record SavedPractice(Guid GameId, DateTimeOffset SavedAt, ReviewMistake Mistake);

public enum ReviewMoveGrade
{
    Best,
    Excellent,
    Good,
    Inaccuracy,
    Mistake,
    Blunder
}

public enum ReviewMotif
{
    None,
    AllowedMate,
    MissedMate,
    HangingPiece
}

public sealed record ReviewMoveAnalysis(ReviewMoveGrade Grade, ComputerMoveCandidate Best,
    ComputerMoveCandidate? Alternative, int? PlayedCentipawns, int? PlayedMateIn, int? CentipawnLoss,
    string BetterNotation, string[] Refutation, string[] RefutationNotation, ReviewMotif Motif,
    char? CapturedPiece = null, string? CaptureSquare = null);
