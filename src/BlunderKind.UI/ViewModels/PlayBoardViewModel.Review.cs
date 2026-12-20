using BlunderKind.Application;
using BlunderKind.Domain;
using BlunderKind.Intelligence;
using BlunderKind.Training;

namespace BlunderKind.UI;

internal sealed partial class PlayBoardViewModel
{
    private CancellationTokenSource? _reviewSearch;
    private Task _reviewFinished = Task.CompletedTask;

    public bool CanReviewCompletedGame => _hasStartedGame && IsFinished && _played.Count > 0;

    public bool HasReviewEngine => FindEngine(ComputerEngine.StockfishId)?.AnalyzePositions is not null;

    public ChessGameSave? CurrentCompletedGame => CanReviewCompletedGame
        ? new(_id, DateTimeOffset.UtcNow, _settings, _played.ToArray(), _clock?.Reading, _game.Outcome, IsFlipped)
        : null;

    public Task<IReadOnlyList<ChessGameSave>> ReadCompletedGamesAsync(CancellationToken cancellationToken)
        => Profile is { } profile ? _store.ReadCompletedAsync(profile.Id, cancellationToken)
            : Task.FromResult<IReadOnlyList<ChessGameSave>>([]);

    public Task<IReadOnlySet<Guid>> ReadReviewedGameIdsAsync(Guid profile, CancellationToken cancellationToken)
        => _store.ReadReviewedGameIdsAsync(profile, cancellationToken);

    public Task<IReadOnlyList<ReviewWeakness>> ReadReviewWeaknessesAsync(Guid profile, CancellationToken cancellationToken)
        => _store.ReadReviewWeaknessesAsync(profile, cancellationToken);

    public GameReview ReflectOnGame(ChessGameSave game) => GameReviewer.Reflect(game, _createBoard, _loadPosition);

    public Task<IReadOnlyDictionary<int, string>> ReadReviewNotesAsync(Guid profileId, Guid gameId, CancellationToken cancellationToken)
        => _store.ReadReviewNotesAsync(profileId, gameId, cancellationToken);

    public Task<bool> SaveReviewNoteAsync(Guid profileId, Guid gameId, int ply, string? note)
        => _store.SaveReviewNoteAsync(profileId, gameId, ply, note);

    public string ExportReviewedGame(ChessGameSave game, IReadOnlyDictionary<int, string> notes)
        => AnalysisStudy.FromCompletedGame(_loadPosition, game, notes).ToPgn();

    public async Task<(GameReview Review, bool FromCache)> ReviewCompletedGameAsync(ChessGameSave game, int depth,
        IProgress<(int Done, int Total)> progress)
    {
        if (game.Outcome is null || game.Moves.Length == 0 || Profile is not { } profile)
        {
            throw new InvalidOperationException("This game cannot be reviewed.");
        }

        CancelGameReview();
        Task previous = _reviewFinished;
        using CancellationTokenSource search = new();
        TaskCompletionSource finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _reviewSearch = search;
        _reviewFinished = finished.Task;
        try
        {
            await previous;
            search.Token.ThrowIfCancellationRequested();
            GameReview? cached = await _store.ReadReviewAsync(profile.Id, game.Id, search.Token);
            if (cached?.Matches(game) != true)
                cached = null;
            if (cached is { Version: GameReview.CurrentVersion } && cached.Depth == depth)
                return (cached, true);

            if (FindEngineForPosition(ComputerEngine.StockfishId, game.Settings.StartingFen)?.AnalyzePositions is not { } analyze)
                return cached is not null ? (cached, true) : throw new InvalidOperationException("Stockfish is required to create a review.");

            progress.Report((0, game.Moves.Length));
            GameReview review;
            try
            {
                review = await GameReviewer.ReviewAsync(game, _createBoard, _loadPosition, analyze, depth, progress, search.Token);
            }
            catch (Exception error) when (cached is not null && error is not OperationCanceledException && !search.IsCancellationRequested)
            {
                System.Diagnostics.Debug.WriteLine(error);
                return (cached, true);
            }
            await _store.SaveReviewAsync(profile.Id, game.Id, review, search.Token);
            return (review, false);
        }
        finally
        {
            if (_reviewSearch == search)
                _reviewSearch = null;

            finished.SetResult();
        }
    }

    public MistakePractice CreateMistakePractice(ReviewMistake mistake)
        => new(_loadPosition(mistake.Before.Fen), new(mistake.Better));

    public async Task<bool?> AssessBetterMoveAsync(ReviewMistake mistake, ReviewMoveAnalysis analysis, ChessMove move,
        int depth, CancellationToken cancellationToken)
    {
        if (move.Uci == analysis.Best.Move)
            return true;
        if (analysis.Alternative is { } alternative && move.Uci == alternative.Move)
            return BetterMovePractice.IsComparable(analysis.Best, alternative);
        if (FindEngine(ComputerEngine.StockfishId)?.AnalyzeMoves is not { } assess)
            return null;

        ComputerMoveCandidates scores = await assess(mistake.Before, depth, [analysis.Best.Move, move.Uci], cancellationToken);
        ComputerMoveCandidate? best = scores.Candidates.FirstOrDefault(candidate => candidate.Move == analysis.Best.Move);
        ComputerMoveCandidate? attempt = scores.Candidates.FirstOrDefault(candidate => candidate.Move == move.Uci);
        return best is not null && attempt is not null ? BetterMovePractice.IsComparable(best, attempt) : null;
    }

    public string DescribeReviewSolution(ReviewMistake mistake, ReviewMoveAnalysis analysis)
    {
        IChessGame board = _loadPosition(mistake.Before.Fen);
        List<string> notation = [];
        foreach (string uci in (analysis.Best.Continuation ?? [analysis.Best.Move]).Take(5))
        {
            if (!board.TryPlay(new(uci)))
                break;

            notation.Add(board.LastMoveNotation ?? uci);
        }

        return notation.Count == 0 ? mistake.BetterNotation : string.Join(' ', notation);
    }

    public RefutationPractice CreateRefutationPractice(ChessGameSave game, ReviewMistake mistake, ReviewMoveAnalysis? analysis)
    {
        LocalChessGame board = OpenGame(game.Settings.StartingFen);
        string[] history = game.Moves[..mistake.Ply];
        foreach (string uci in history)
        {
            if (!board.TryPlay(new(uci)))
                throw new InvalidDataException("The saved game contains an illegal move.");
        }

        return new(board, history, analysis?.Refutation ?? []);
    }

    public async Task<ComputerMoveCandidates?> AnalyzeRefutationAsync(ChessGameSave game, RefutationPractice practice,
        int depth, CancellationToken cancellationToken)
    {
        if (FindEngineForPosition(ComputerEngine.StockfishId, game.Settings.StartingFen) is not { } engine)
            return null;

        string[] moves = [.. practice.Moves];
        if (engine.FindTimedMove is { } timed)
            return await timed(moves, new(1, depth), cancellationToken);

        return engine.FindCandidates is { } find ? await find(moves, depth, 1, cancellationToken) : null;
    }

    public Task<IReadOnlyList<SavedPractice>> ReadSavedPracticeAsync(Guid? gameId = null, CancellationToken cancellationToken = default)
        => Profile is { } profile ? _store.ReadSavedPracticeAsync(profile.Id, gameId, cancellationToken)
            : Task.FromResult<IReadOnlyList<SavedPractice>>([]);

    public Task SetSavedPracticeAsync(SavedPractice item, bool saved)
        => Profile is { } profile ? _store.SetSavedPracticeAsync(profile.Id, item, saved)
            : throw new InvalidOperationException("Select a local profile to save practice.");

    public void CancelGameReview() => _reviewSearch?.Cancel();
}
