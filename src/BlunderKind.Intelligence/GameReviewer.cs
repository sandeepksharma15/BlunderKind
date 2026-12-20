using BlunderKind.Application;
using BlunderKind.Domain;

namespace BlunderKind.Intelligence;

public static class GameReviewer
{
    private static IChessGame Replay(ChessGameSave game, Func<IChessGame> createGame,
        Func<string, IChessGame> loadPosition, CancellationToken cancellationToken, out ChessPosition[] positions, out string[] notation)
    {
        IChessGame board = game.Settings.StartingFen is { } fen ? loadPosition(fen) : createGame();
        positions = new ChessPosition[game.Moves.Length + 1];
        notation = new string[game.Moves.Length];
        positions[0] = board.Position;
        for (int index = 0; index < game.Moves.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!board.TryPlay(new ChessMove(game.Moves[index])))
                throw new InvalidDataException("The saved game contains an illegal move.");

            notation[index] = board.LastMoveNotation ?? game.Moves[index];
            positions[index + 1] = board.Position;
        }

        return board;
    }

    public static GameReview Reflect(ChessGameSave game, Func<IChessGame> createGame, Func<string, IChessGame> loadPosition,
        CancellationToken cancellationToken = default)
    {
        Replay(game, createGame, loadPosition, cancellationToken, out ChessPosition[] positions, out string[] notation);
        return new(1, game.Moves, notation, positions, []);
    }

    public static async Task<GameReview> ReviewAsync(ChessGameSave game, Func<IChessGame> createGame,
        Func<string, IChessGame> loadPosition, AnalyzeGamePositions analyze, int depth,
        IProgress<(int Done, int Total)> progress, CancellationToken cancellationToken)
    {
        IChessGame board = Replay(game, createGame, loadPosition, cancellationToken,
            out ChessPosition[] positions, out string[] notation);
        ChessOutcome? terminalOutcome = board.GetLegalMoves().Count == 0 ? board.BoardOutcome : null;
        int count = terminalOutcome is null ? positions.Length : game.Moves.Length;
        IReadOnlyList<ComputerMoveCandidates?> scores = await analyze(game.Moves, count, depth, progress, cancellationToken)
            .ConfigureAwait(false);
        if (scores.Count != count)
            throw new InvalidDataException("Stockfish did not return a usable review.");

        ReviewMoveAnalysis?[] analysis = new ReviewMoveAnalysis?[game.Moves.Length];
        List<ReviewMistake> mistakes = [];
        for (int index = 0; index < analysis.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Best(scores[index]) is not { } best)
                continue;

            string played = game.Moves[index];
            IChessGame alternate = loadPosition(positions[index].Fen);
            ComputerMoveCandidate? alternative = scores[index]?.Candidates.FirstOrDefault(candidate =>
                candidate.Move != best.Move && CanPlay(alternate, candidate.Move));
            if (!TryPlay(alternate, best.Move))
                continue;

            string betterNotation = alternate.LastMoveNotation ?? best.Move;
            ChessPosition betterPosition = alternate.Position;
            best = best with { Continuation = ValidateLine(alternate, best).Moves };
            ComputerMoveCandidate? reply = index + 1 < count ? Best(scores[index + 1]) : null;
            ComputerMoveCandidate? fromRoot = played == best.Move ? best : scores[index]?.Candidates
                .FirstOrDefault(candidate => candidate.Move == played);
            if (fromRoot is null && index + 1 < count && reply is null)
                continue;

            int? playedMate = index + 1 == count && terminalOutcome is not null
                ? terminalOutcome.Reason == ChessEndReason.Checkmate ? 1 : null
                : fromRoot is not null ? fromRoot.MateIn : -reply?.MateIn;
            int? playedCp = playedMate.HasValue ? null
                : index + 1 == count && terminalOutcome is not null ? 0
                : fromRoot?.Centipawns ?? -(reply?.Centipawns ?? 0);

            int? loss = best.MateIn is null && playedCp.HasValue
                ? (int)Math.Clamp((long)best.Centipawns - playedCp.Value, 0, int.MaxValue) : null;
            ReviewMoveGrade grade = Grade(played == best.Move, best.MateIn, playedMate, loss);
            ReviewMotif motif = ReviewMotif.None;
            string[] refutation = [];
            string[] refutationNotation = [];
            char? captured = null;
            string? captureSquare = null;

            if (grade >= ReviewMoveGrade.Inaccuracy)
            {
                motif = best.MateIn is > 0 ? ReviewMotif.MissedMate
                    : playedMate is < 0 && best.MateIn is not < 0 ? ReviewMotif.AllowedMate : ReviewMotif.None;
                if (reply is not null)
                {
                    IChessGame playedBoard = loadPosition(positions[index + 1].Fen);
                    if (TryPlay(playedBoard, reply.Move))
                    {
                        if (motif == ReviewMotif.None)
                        {
                            string destination = reply.Move[2..4];
                            char target = PieceAt(positions[index + 1], destination);
                            bool whiteMoved = positions[index].SideToMove == ChessColor.White;
                            if (target != '\0' && char.IsUpper(target) == whiteMoved
                                && char.ToLowerInvariant(target) is not ('p' or 'k')
                                && !playedBoard.GetLegalMoves().Any(move => move.Uci.AsSpan(2, 2).SequenceEqual(destination)))
                            {
                                motif = ReviewMotif.HangingPiece;
                                captured = target;
                                captureSquare = destination;
                            }
                        }

                        (refutation, refutationNotation) = ValidateLine(playedBoard, reply);
                    }
                }

                string reason = motif switch
                {
                    ReviewMotif.AllowedMate => "Allowed forced mate",
                    ReviewMotif.MissedMate => "Missed a forced mate",
                    _ => "Significantly worsened the position"
                };
                mistakes.Add(new(index + 1, positions[index], positions[index + 1], betterPosition,
                    played, best.Move, notation[index], betterNotation, reason));
            }

            analysis[index] = new(grade, best, alternative is null ? null : alternative with { Continuation = null }, playedCp, playedMate, loss, betterNotation,
                refutation, refutationNotation, motif, captured, captureSquare);
        }

        if (analysis.All(move => move is null))
            throw new InvalidDataException("Stockfish did not return a usable review.");

        return new(GameReview.CurrentVersion, game.Moves, notation, positions, [.. mistakes])
        {
            Depth = depth,
            Analysis = analysis
        };
    }

    private static ComputerMoveCandidate? Best(ComputerMoveCandidates? position)
        => position?.Candidates.FirstOrDefault(candidate => candidate.Move == position.BestMove);

    private static ReviewMoveGrade Grade(bool matchesBest, int? bestMate, int? playedMate, int? loss)
    {
        if (matchesBest)
            return ReviewMoveGrade.Best;

        if ((bestMate is > 0 && playedMate is not > 0) || (playedMate is < 0 && bestMate is not < 0))
            return ReviewMoveGrade.Blunder;

        if (bestMate is < 0 && playedMate is < 0 && playedMate > bestMate)
            return ReviewMoveGrade.Mistake;

        return loss switch
        {
            > 250 => ReviewMoveGrade.Blunder,
            > 120 => ReviewMoveGrade.Mistake,
            > 60 => ReviewMoveGrade.Inaccuracy,
            > 25 => ReviewMoveGrade.Good,
            _ => ReviewMoveGrade.Excellent
        };
    }

    private static bool CanPlay(IChessGame board, string uci)
        => board.GetLegalMoves().Any(move => move.Uci == uci);

    private static bool TryPlay(IChessGame board, string uci)
        => CanPlay(board, uci) && board.TryPlay(new(uci));

    private static (string[] Moves, string[] Notation) ValidateLine(IChessGame board, ComputerMoveCandidate candidate)
    {
        List<string> moves = [candidate.Move];
        List<string> notation = [board.LastMoveNotation ?? candidate.Move];
        if (candidate.Continuation is { Count: > 0 } line && line[0] == candidate.Move)
        {
            for (int index = 1; index < line.Count && TryPlay(board, line[index]); index++)
            {
                moves.Add(line[index]);
                notation.Add(board.LastMoveNotation ?? line[index]);
            }
        }
        return ([.. moves], [.. notation]);
    }

    private static char PieceAt(ChessPosition position, string square)
        => position.ReadPieces()[((('8' - square[1]) * 8) + square[0]) - 'a'];
}
