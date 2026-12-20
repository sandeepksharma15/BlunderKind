using BlunderKind.Application;
using BlunderKind.Domain;

namespace BlunderKind.Engine;

public static class UciComputerEngines
{
    public static IReadOnlyList<ComputerEngine> Discover(string stockfishPath, string berserkPath)
    {
        List<ComputerEngine> engines = [];
        AddIfPresent(engines, ComputerEngine.StockfishId, "Stockfish", stockfishPath);
        AddIfPresent(engines, ComputerEngine.BerserkId, "Berserk", berserkPath);
        return engines;
    }

    public static ComputerEngine Create(string id, string name, string path)
        => Create(id, name, path, null);

    private static ComputerEngine Create(string id, string name, string path, string? fen)
        => new(id, name,
            (moves, cancellationToken) => FindMoveAsync(path, fen, moves,
                moveTime: id == ComputerEngine.LeelaId ? TimeSpan.FromSeconds(2) : null, cancellationToken: cancellationToken),
            cancellationToken => ReadNameAsync(path, cancellationToken),
            id == ComputerEngine.StockfishId
                ? (moves, skillLevel, cancellationToken) => FindMoveAsync(path, fen, moves, skillLevel: skillLevel, cancellationToken: cancellationToken)
                : null,
            id == ComputerEngine.StockfishId ? new StockfishEloControl(
                cancellationToken => ReadEloRangeAsync(path, cancellationToken),
                (moves, elo, cancellationToken) => FindMoveAsync(path, fen, moves, targetElo: elo, cancellationToken: cancellationToken)) : null,
            id == ComputerEngine.StockfishId
                ? (moves, depth, count, cancellationToken) => FindCandidatesAsync(path, fen, moves, depth, count, cancellationToken)
                : null,
            id == ComputerEngine.StockfishId
                ? (moves, count, depth, progress, cancellationToken) => AnalyzePositionsAsync(path, fen, moves, count, depth, progress, cancellationToken)
                : null,
            id == ComputerEngine.StockfishId
                ? (moves, candidates, cancellationToken) => AnalyzeDestinationsAsync(path, fen, moves, candidates, cancellationToken)
                : null,
            id == ComputerEngine.StockfishId
                ? (position, depth, count, cancellationToken) => AnalyzePositionAsync(path, position, depth, count, cancellationToken)
                : null)
        {
            FromPosition = initialFen => Create(id, name, path, initialFen),
            FindTimedMove = (moves, limit, cancellationToken) => FindTimedMoveAsync(path, fen, moves, limit, cancellationToken),
            AnalyzeMoves = id == ComputerEngine.StockfishId
                ? (position, depth, moves, cancellationToken) => AnalyzePositionAsync(path, position, depth, moves.Count, cancellationToken, moves)
                : null
        };

    private static void AddIfPresent(List<ComputerEngine> engines, string id, string name, string path)
    {
        if (File.Exists(path))
            engines.Add(Create(id, name, path));
    }

    private static Task<string> ReadNameAsync(string path, CancellationToken cancellationToken)
        => Task.Run(async () =>
        {
            await using UciEngineProcess engine = await UciEngineProcess.StartAsync(path, null, null, 1, cancellationToken).ConfigureAwait(false);
            return engine.Name;
        }, cancellationToken);

    private static Task<StockfishEloRange?> ReadEloRangeAsync(string path, CancellationToken cancellationToken)
        => Task.Run(async () =>
        {
            await using UciEngineProcess engine = await UciEngineProcess.StartAsync(path, null, null, 1, cancellationToken).ConfigureAwait(false);
            return engine.EloRange;
        }, cancellationToken);

    private static Task<ComputerMoveCandidates> FindCandidatesAsync(string path, string? fen, IReadOnlyList<string> moves,
        int depth, int count, CancellationToken cancellationToken)
        => Task.Run(async () =>
        {
            await using UciEngineProcess engine = await UciEngineProcess.StartAsync(path, null, null, count, ChessPosition.HasChess960CastlingRights(fen), cancellationToken)
                .ConfigureAwait(false);
            UciCandidates candidates = new(depth);
            string best = await engine.FindMoveAsync(fen, moves, depth, candidates.Read, null, cancellationToken).ConfigureAwait(false);
            return new ComputerMoveCandidates(best, candidates.Moves);
        }, cancellationToken);

    private static Task<ComputerMoveCandidates> AnalyzePositionAsync(string path, ChessPosition position,
        int depth, int count, CancellationToken cancellationToken, IReadOnlyList<string>? searchMoves = null)
        => Task.Run(async () =>
        {
            await using UciEngineProcess engine = await UciEngineProcess.StartAsync(path, null, null, count, ChessPosition.HasChess960CastlingRights(position.Fen), cancellationToken)
                .ConfigureAwait(false);
            UciCandidates candidates = new(latestIterationOnly: searchMoves is not null);
            string best = await engine.FindPositionMoveAsync(position.Fen, depth, candidates.Read, searchMoves, cancellationToken)
                .ConfigureAwait(false);
            return new ComputerMoveCandidates(best, candidates.Moves);
        }, cancellationToken);

    private static Task<IReadOnlyList<ComputerMoveCandidates?>> AnalyzePositionsAsync(string path, string? fen, string[] moves,
        int positionCount, int depth, IProgress<(int Done, int Total)> progress, CancellationToken cancellationToken)
        => Task.Run<IReadOnlyList<ComputerMoveCandidates?>>(async () =>
        {
            await using UciEngineProcess engine = await UciEngineProcess.StartAsync(path, null, null, 2, ChessPosition.HasChess960CastlingRights(fen), cancellationToken).ConfigureAwait(false);
            ComputerMoveCandidates?[] scores = new ComputerMoveCandidates?[positionCount];
            for (int ply = 0; ply < positionCount; ply++)
            {
                UciCandidates candidates = new(latestIterationOnly: true);
                string best = await engine.FindMoveAsync(fen, new ArraySegment<string>(moves, 0, ply), depth, candidates.Read, null, cancellationToken).ConfigureAwait(false);
                scores[ply] = new(best, candidates.Moves);
                progress.Report((ply + 1, positionCount));
            }

            return scores;
        }, cancellationToken);

    private static Task<LegalDestinationScores> AnalyzeDestinationsAsync(string path, string? fen, IReadOnlyList<string> moves,
        IReadOnlyList<ChessMove> candidates, CancellationToken cancellationToken)
        => Task.Run(async () =>
        {
            await using UciEngineProcess engine = await UciEngineProcess.StartAsync(path, null, null, 1, ChessPosition.HasChess960CastlingRights(fen), cancellationToken).ConfigureAwait(false);
            const int depth = 8;
            ComputerMoveCandidate best = await ReadScoreAsync(engine, fen, moves, depth, null, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidDataException("Stockfish did not score its preferred move.");

            List<ComputerMoveCandidate> scores = [];
            foreach (IGrouping<string, ChessMove> destination in candidates.GroupBy(move => move.Uci[2..4]))
            {
                string[] allowed = [.. destination.Select(move => move.Uci)];
                ComputerMoveCandidate? score = allowed.Contains(best.Move) ? best
                    : await ReadScoreAsync(engine, fen, moves, depth, allowed, cancellationToken).ConfigureAwait(false);
                if (score is not null && allowed.Contains(score.Move))
                    scores.Add(score);
            }

            return new LegalDestinationScores(best, scores);
        }, cancellationToken);

    private static async Task<ComputerMoveCandidate?> ReadScoreAsync(UciEngineProcess engine, string? fen,
        IReadOnlyList<string> moves, int depth, IReadOnlyList<string>? searchMoves, CancellationToken cancellationToken)
    {
        UciCandidates candidates = new(depth);
        string best = await engine.FindMoveAsync(fen, moves, depth, candidates.Read, searchMoves, cancellationToken).ConfigureAwait(false);
        return candidates.Moves.FirstOrDefault(candidate => candidate.Move == best);
    }

    private static Task<ComputerMoveCandidates> FindTimedMoveAsync(string path, string? fen, IReadOnlyList<string> moves,
        ComputerSearchLimit limit, CancellationToken cancellationToken)
        => Task.Run(async () =>
        {
            await using UciEngineProcess engine = await UciEngineProcess.StartAsync(path, limit.Skill, limit.Elo,
                limit.CandidateCount, ChessPosition.HasChess960CastlingRights(fen), cancellationToken).ConfigureAwait(false);
            UciCandidates candidates = new();
            string best = await engine.FindMoveAsync(fen, moves, limit.Depth, candidates.Read, null, cancellationToken,
                TimeSpan.FromSeconds(limit.Seconds)).ConfigureAwait(false);
            return new ComputerMoveCandidates(best, candidates.Moves);
        }, cancellationToken);

    private static Task<string> FindMoveAsync(string path, string? fen, IReadOnlyList<string> moves,
        int? skillLevel = null, int? targetElo = null, TimeSpan? moveTime = null, CancellationToken cancellationToken = default)
        => Task.Run(async () =>
        {
            await using UciEngineProcess engine = await UciEngineProcess.StartAsync(path, skillLevel, targetElo, 1, ChessPosition.HasChess960CastlingRights(fen), cancellationToken).ConfigureAwait(false);
            int? depth = moveTime.HasValue ? null : skillLevel is null && targetElo is null ? 8 : 12;
            return await engine.FindMoveAsync(fen, moves, depth, null, null, cancellationToken, moveTime).ConfigureAwait(false);
        }, cancellationToken);
}
