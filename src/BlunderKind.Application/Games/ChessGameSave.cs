using BlunderKind.Domain;

namespace BlunderKind.Application;

public enum ComputerColorChoice
{
    White,
    Black,
    Random
}

public sealed record EngineMatchSettings(string WhiteEngineId, string BlackEngineId);

public sealed record ComputerEngine(string Id, string Name, FindComputerMove FindMove,
    Func<CancellationToken, Task<string>>? ReadName = null, FindComputerMoveAtSkill? FindMoveAtSkill = null,
    StockfishEloControl? EloControl = null, FindComputerCandidates? FindCandidates = null,
    AnalyzeGamePositions? AnalyzePositions = null, AnalyzeLegalDestinations? AnalyzeDestinations = null,
    AnalyzeChessPosition? AnalyzePosition = null)
{
    public const string StockfishId = "stockfish";
    public const string BerserkId = "berserk";
    public const string LeelaId = "lc0";

    public FindTimedComputerMove? FindTimedMove { get; init; }
    public AnalyzeChessMoves? AnalyzeMoves { get; init; }
    public Func<string, ComputerEngine>? FromPosition { get; init; }

    public override string ToString() => Name;
}

public enum PlayRules
{
    Practice,
    Unassisted,
    Rated
}

public sealed record GameSettings(
    ChessTimeControl TimeControl,
    bool ComputerOpponent,
    ChessColor PlayerColor = ChessColor.White,
    CustomClockSettings? CustomClock = null,
    EngineMatchSettings? EngineMatch = null,
    string? OpponentId = null,
    StockfishEloSettings? StockfishElo = null,
    int OpponentVersion = 0,
    PlayRules Rules = PlayRules.Practice,
    bool BlunderAlertsEnabled = false,
    bool PracticeAnalysisEnabled = false,
    bool LegalMarkersEnabled = true)
{
    public bool BlunderGuardEnabled { get; init; }

    public string? StartingFen { get; init; }

    public MaterialOdds? Odds { get; init; }

    public string? OpeningId { get; init; }

    public int? Chess960Index { get; init; }

    public string? ComputerEngineId { get; init; }
    public CustomClockSettings? ComputerClock { get; init; }
    public int? ComputerThinkSeconds { get; init; }
    public StockfishOpponent? CustomOpponent { get; init; }
    public LocalRatedMatch? RatedMatch { get; init; }

    public StockfishOpponent? ResolveOpponent() => CustomOpponent ?? StockfishOpponent.Find(OpponentId);

    public static GameSettings ForNewGame(ChessTimeControl timeControl, bool computerOpponent,
        ComputerColorChoice color, CustomClockSettings? customClock, Random? random = null)
    {
        if (timeControl == ChessTimeControl.Custom && customClock is null)
            throw new ArgumentNullException(nameof(customClock));

        ChessColor player = (computerOpponent ? color : ComputerColorChoice.White) switch
        {
            ComputerColorChoice.White => ChessColor.White,
            ComputerColorChoice.Black => ChessColor.Black,
            ComputerColorChoice.Random => (random ?? Random.Shared).Next(2) == 0 ? ChessColor.White : ChessColor.Black,
            _ => throw new ArgumentOutOfRangeException(nameof(color))
        };
        return new(timeControl, computerOpponent, player, timeControl == ChessTimeControl.Custom ? customClock : null);
    }
}

public sealed record LocalProfile(Guid Id, string Name, bool IntroductionSeen = false)
{
    public ProfileAvatar Avatar { get; init; } = new(ProfileAvatarKind.Default);
}

public enum ProfileAvatarKind
{
    Default = 0,
    Wizard = 1,
    Knight = 2,
    Rook = 3,
    Imported = 4
}

public sealed record ProfileAvatar(ProfileAvatarKind Kind, byte[]? Png = null)
{
    public const int MaximumPngSize = 128 * 1024;
}

public sealed record LocalProfileSelection(LocalProfile Active, IReadOnlyList<LocalProfile> Profiles);

public sealed record ChessGameSave(
    Guid Id,
    DateTimeOffset UpdatedAt,
    GameSettings Settings,
    string[] Moves,
    ClockReading? Clock,
    ChessOutcome? Outcome,
    bool Flipped,
    bool EngineMatchPaused = false);

public enum LastMoveIndicator
{
    SquaresAndArrow = 0,
    Squares = 1,
    Arrow = 2,
    Circles = 3
}

public enum PieceInputMode
{
    ClickAndDrag = 0,
    ClickOrTap = 1,
    DragOnly = 2
}

public sealed record AppearanceSettings(string BoardId, string PieceSetId)
{
    public LastMoveIndicator LastMoveIndicator { get; init; }

    public bool GameplaySoundsMuted { get; init; }

    public PieceInputMode PieceInput { get; init; }

    public bool AnimatePieceMoves { get; init; }

    public bool ShowAttackHeatmap { get; init; }

    public bool ShowHangingPieces { get; init; }

    public string? DefaultEngineId { get; init; }
}

public sealed record AnalysisStudyEntry(Guid Id, string Name)
{
    public ChessColor? RepertoireSide { get; init; }
}

public sealed record LessonProgress(string Track, string Lesson, int NextExercise, bool Completed);

public interface IChessGameStore
{
    Task<AppearanceSettings?> ReadAppearanceAsync(CancellationToken cancellationToken = default);

    Task SaveAppearanceAsync(AppearanceSettings appearance, CancellationToken cancellationToken = default);

    Task<LocalProfileSelection> ReadProfilesAsync(CancellationToken cancellationToken = default);

    Task<LocalProfile> CreateProfileAsync(string name, CancellationToken cancellationToken = default);

    Task SelectProfileAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task MarkIntroductionSeenAsync(Guid profileId, CancellationToken cancellationToken = default);

    Task SaveProfileAvatarAsync(Guid profileId, ProfileAvatar avatar, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StockfishOpponent>> ReadCustomOpponentsAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task SaveCustomOpponentAsync(Guid profileId, StockfishOpponent opponent, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChessGameSave>> ReadUnfinishedAsync(Guid profileId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChessGameSave>> ReadCompletedAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task<LocalEloRating?> ReadLocalRatingAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task<LocalRatingSummary> ReadLocalRatingsAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, LocalRatingChange>> ReadLocalRatingChangesAsync(Guid profileId, Guid? gameId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LessonProgress>> ReadLessonProgressAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task SaveLessonProgressAsync(Guid profileId, LessonProgress progress, CancellationToken cancellationToken = default);
    Task<GameReview?> ReadReviewAsync(Guid profileId, Guid gameId, CancellationToken cancellationToken = default);

    Task SaveReviewAsync(Guid profileId, Guid gameId, GameReview review, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<int, string>> ReadReviewNotesAsync(Guid profileId, Guid gameId, CancellationToken cancellationToken = default);

    Task<bool> SaveReviewNoteAsync(Guid profileId, Guid gameId, int ply, string? note, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReviewWeakness>> ReadReviewWeaknessesAsync(Guid profileId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PersonalPuzzleReview>> ReadPersonalPuzzlesAsync(Guid profileId, CancellationToken cancellationToken = default);

    Task<bool> UpdatePersonalPuzzleAsync(Guid profileId, PersonalPuzzleReview previous, SpacedReviewSchedule schedule,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SavedPractice>> ReadSavedPracticeAsync(Guid profileId, Guid? gameId = null,
        CancellationToken cancellationToken = default);

    Task SetSavedPracticeAsync(Guid profileId, SavedPractice practice, bool saved, CancellationToken cancellationToken = default);

    Task SaveAsync(Guid profileId, ChessGameSave game, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AnalysisStudyEntry>> ReadAnalysisLibraryAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GameLibraryStudy>> ReadGameLibraryStudiesAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<Guid>> ReadReviewedGameIdsAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task SaveAnalysisStudiesAsync(Guid profileId, IReadOnlyList<AnalysisStudyImport> studies, CancellationToken cancellationToken = default);
    Task<string?> ReadAnalysisStudyAsync(Guid profileId, Guid studyId, CancellationToken cancellationToken = default);
    Task SaveAnalysisStudyAsync(Guid profileId, AnalysisStudyEntry entry, string pgn, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RepertoireStudy>> ReadRepertoireStudiesAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RepertoireReview>> ReadRepertoireReviewsAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task<bool> SaveRepertoireReviewAsync(Guid profileId, RepertoireReview review, RepertoireReview? previous,
        CancellationToken cancellationToken = default);
}

public sealed record ComputerSearchLimit(int Seconds, int Depth, int CandidateCount = 1, int? Skill = null, int? Elo = null)
{
    public const int MaximumSeconds = 30;
}

public delegate Task<ComputerMoveCandidates> FindTimedComputerMove(IReadOnlyList<string> moves, ComputerSearchLimit limit,
    CancellationToken cancellationToken);

public delegate Task<string> FindComputerMove(IReadOnlyList<string> moves, CancellationToken cancellationToken);

public delegate Task<string> FindComputerMoveAtSkill(IReadOnlyList<string> moves, int skillLevel, CancellationToken cancellationToken);
