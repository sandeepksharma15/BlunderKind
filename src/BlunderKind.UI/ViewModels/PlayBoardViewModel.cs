using System.Diagnostics;
using BlunderKind.Application;
using BlunderKind.Domain;
using BlunderKind.Intelligence;
using BlunderKind.Training;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

internal sealed partial class PlayBoardViewModel
{
    #region Fields

    private readonly Func<IChessGame> _createBoard;
    private readonly Func<string, IChessGame> _loadPosition;
    private readonly IChessGameStore _store;
    private readonly List<ComputerEngine> _engines;
    private readonly Func<string, IProgress<int>, CancellationToken, Task<ComputerEngine>>? _installEngine;
    private readonly IReadOnlyList<string> _downloadableEngines;
    private readonly Func<string, CancellationToken, Task<ComputerEngine>>? _registerEngine;
    private readonly Action<string>? _playSound;
    private readonly List<string> _moves = [];
    private readonly List<string> _played = [];
    private LocalChessGame _game;
    private GameSettings _settings = new(ChessTimeControl.Untimed, false);
    private Guid _id = Guid.NewGuid();
    private ChessClock? _clock;
    private CancellationTokenSource? _search;
    private Task _engineJob = Task.CompletedTask;
    private long _lastCheckpoint = Stopwatch.GetTimestamp();
    private bool _active;
    private bool _initialized;
    private bool _engineFailed;
    private bool _engineMatchPaused;
    private bool _hasStartedGame;
    private IReadOnlyList<ChessMove> _legalMoves = [];
    private ChessMove[] _promotionMoves = [];
    private char[] _pieces = [];
    private BoardVision? _boardVision;
    private ChessColor _turn;

    #endregion

    #region Constructors

    public PlayBoardViewModel(Func<IChessGame> createBoard, Func<string, IChessGame> loadPosition,
        IChessGameStore store, IReadOnlyList<ComputerEngine> engines,
        Func<string, CancellationToken, Task<ComputerEngine>>? registerEngine,
        Action<string>? playSound = null,
        Func<string, IProgress<int>, CancellationToken, Task<ComputerEngine>>? installEngine = null,
        IReadOnlyList<string>? downloadableEngines = null)
    {
        _createBoard = createBoard;
        _loadPosition = loadPosition;
        _store = store;
        _engines = [.. engines];
        _installEngine = installEngine;
        _downloadableEngines = downloadableEngines ?? [];
        _registerEngine = registerEngine;
        _playSound = playSound;
        _game = new(_createBoard());
        StartingPosition = _game.Position;
        ReadPosition();
    }

    #endregion

    #region Properties

    public event EventHandler? Changed;

    public event EventHandler? ClockChanged;

    public string? SelectedSquare { get; private set; }

    public ChessMove? LastMove { get; private set; }

    public bool IsPromotionPending => _promotionMoves.Length != 0;

    public bool IsNewGamePending { get; private set; }

    public bool IsSavedGamesOpen { get; private set; }

    public bool IsProfilesOpen { get; private set; }

    public bool IsIntroductionOpen { get; private set; }

    public bool IsHome { get; private set; } = true;

    public bool CanContinue => _hasStartedGame && !IsFinished;

    public bool IsDismissingIntroduction { get; private set; }

    public LocalProfile? Profile { get; private set; }

    public IReadOnlyList<LocalProfile> Profiles { get; private set; } = [];

    public string? ProfileError { get; private set; }

    public bool IsLoading { get; private set; }

    public bool IsFlipped { get; private set; }

    public IReadOnlyList<ComputerEngine> Engines => _engines;

    public bool CanAddEngine => _registerEngine is not null;

    public bool CanInstallEngine(string id) => _installEngine is not null && _downloadableEngines.Contains(id);

    public bool CanPlayComputer => FindEngine(ComputerEngine.StockfishId) is not null;

    public bool CanRetryComputer => _engineFailed && TurnEngine is not null && !_engineMatchPaused;

    public bool CanPauseEngineMatch => _settings.EngineMatch is not null && !IsFinished;

    public bool IsEngineMatchPaused => _engineMatchPaused;

    public bool CanClaimDraw => !_engineFailed && !IsComputerTurn
        && (_game.CanClaimDraw(DrawClaim.ThreefoldRepetition) || _game.CanClaimDraw(DrawClaim.FiftyMoves));

    public bool IsFinished => _game.Outcome is not null;

    public bool IsComputerTurn => !IsFinished && (_settings.EngineMatch is not null
        || _settings.ComputerOpponent && _turn != _settings.PlayerColor);

    public ClockReading? Clock => _clock?.Reading;

    public bool IsWhiteTurn => _turn == ChessColor.White;

    public ChessPosition StartingPosition { get; private set; }

    public int PositionRevision { get; private set; }

    public BoardVision CurrentBoardVision => _boardVision ??= BoardVision.FromPieces(_pieces);

    public GameSettings Settings => _settings;

    public StockfishOpponent? Opponent => _settings.ResolveOpponent();
    public IReadOnlyList<StockfishOpponent> CustomOpponents { get; private set; } = [];

    public Guid GameId => _id;

    public string? Notice { get; private set; }

    public IReadOnlyList<ChessGameSave> SavedGames { get; private set; } = [];

    public IReadOnlyList<string> Moves => _moves;

    public string Status => DescribeOutcome(_game.Outcome) ?? (_engineMatchPaused ? Translate("MatchPaused")
        : _engineFailed ? Translate("ComputerPlayPaused")
        : IsChoosingComputerMove ? Translate("ChooseMoveFor", TurnName)
        : IsComputerTurn ? Translate("EngineThinking", Opponent?.Name ?? TurnEngine?.Name ?? Translate("Engine"))
        : _game.IsInCheck ? Translate("ToMoveInCheck", TurnName) : Translate("ToMove", TurnName));

    public static string? DescribeOutcome(ChessOutcome? outcome) => outcome switch
    {
        { Reason: ChessEndReason.Checkmate, Winner: ChessColor.White } => Translate("WhiteWinsByCheckmate"),
        { Reason: ChessEndReason.Checkmate, Winner: ChessColor.Black } => Translate("BlackWinsByCheckmate"),
        { Reason: ChessEndReason.Stalemate } => Translate("DrawByStalemate"),
        { Reason: ChessEndReason.DeadPosition } => Translate("DrawByDeadPosition"),
        { Reason: ChessEndReason.ThreefoldRepetition } => Translate("DrawByThreefoldRepetition"),
        { Reason: ChessEndReason.FivefoldRepetition } => Translate("DrawByFivefoldRepetition"),
        { Reason: ChessEndReason.FiftyMoveRule } => Translate("DrawByThe50MoveRule"),
        { Reason: ChessEndReason.SeventyFiveMoveRule } => Translate("DrawByThe75MoveRule"),
        { Reason: ChessEndReason.Timeout, Winner: ChessColor.White } => Translate("WhiteWinsOnTime"),
        { Reason: ChessEndReason.Timeout, Winner: ChessColor.Black } => Translate("BlackWinsOnTime"),
        { Reason: ChessEndReason.Timeout } => Translate("DrawOnTime"),
        { Reason: ChessEndReason.Resignation, Winner: ChessColor.White } => Translate("WhiteWinsByResignation"),
        { Reason: ChessEndReason.Resignation, Winner: ChessColor.Black } => Translate("BlackWinsByResignation"),
        { Reason: ChessEndReason.Resignation } => Translate("DrawOnResignation"),
        { Reason: ChessEndReason.DrawAgreement } => Translate("DrawByAgreement"),
        { } => Translate("GameOver"),
        _ => null
    };

    public string Hint => _game.Outcome is { Reason: ChessEndReason.Timeout, Winner: null }
        ? Translate("TheOpponentCannotCheckmateFromThisPosition")
        : IsFinished ? Translate("StartANewGameToPlayAgain")
        : _settings.EngineMatch is not null ? Translate("ToMove", TurnName)
        : IsChoosingComputerMove ? Translate("ComputerMoveHelp")
        : IsComputerMoveRequested ? Translate("ComputerReplyHelp")
        : IsComputerTurn ? Translate("YouPlay", SideName(_settings.PlayerColor))
        : SelectedSquare is null ? (ShowLegalMarkers ? Translate("SelectAPieceToSeeItsLegalMoves") : Translate("SelectAPieceToMove"))
        : Translate("ChooseDestination", SelectedSquare);

    public bool IsStarting { get; private set; } = true;

    public bool IsSettingsOpen { get; private set; }

    public AppearanceSettings? Appearance { get; private set; }

    private ComputerEngine? TurnEngine => FindMatchEngine(_settings.EngineMatch is { } match
        ? (IsWhiteTurn ? match.WhiteEngineId : match.BlackEngineId)
        : _settings.ComputerEngineId ?? ComputerEngine.StockfishId);

    private string TurnName => SideName(_turn);

    private bool CanUseBoard => IsMatchActionAvailable && !IsComputerTurn && PendingMatchDecision is null;

    private bool CanMoveOnBoard => IsMatchActionAvailable && PendingMatchDecision is null
        && (!IsComputerTurn || IsChoosingComputerMove);

    #endregion

    #region Methods

    public async Task InitializeAsync()
    {
        if (_initialized || IsLoading)
            return;

        Task minimumSplashTime = Task.Delay(TimeSpan.FromSeconds(2.5));
        _initialized = true;
        IsLoading = true;
        Publish();
        try
        {
            LocalProfileSelection selection = await _store.ReadProfilesAsync();
            Profiles = selection.Profiles;
            Profile = selection.Active;
            SavedGames = await _store.ReadUnfinishedAsync(Profile.Id);
            CustomOpponents = await _store.ReadCustomOpponentsAsync(Profile.Id);
            if ((SavedGames.Count > 0 ? SavedGames[0] : null) is { } latest)
                Restore(latest);
            Appearance = await _store.ReadAppearanceAsync();

        }
        catch (Exception error)
        {
            ReportStorageError("Saved games and settings could not be loaded.", error);
        }
        finally
        {
            await minimumSplashTime;
            IsStarting = false;
            IsLoading = false;
            RunCurrentTurn();
            Publish();
        }
    }

    public async Task OpenHomeAsync()
    {
        if (IsHome)
            return;

        PauseTurn();
        IsHome = true;
        await PersistAsync();
        Publish();
    }

    public void ContinueGame()
    {
        if (!CanContinue || IsLoading || Profile is null)
            return;

        IsSavedGamesOpen = false;
        IsHome = false;
        RunCurrentTurn();
        Publish();
    }

    public SkillAssessment CreateAssessment() => new(_loadPosition);

    public ChessLessonSession OpenLesson(ChessLesson lesson, int startAt = 0) => new(lesson, _loadPosition, startAt);

    public Task<ChessLesson> ImportFenChallengeAsync(string fen, CancellationToken cancellationToken)
        => Task.Run(() => FenMateChallenge.Create(fen, _loadPosition, cancellationToken), cancellationToken);

    public Task<MateSearchResult> FindForcedMateAsync(string fen, int maximumMoves, CancellationToken cancellationToken)
        => Task.Run(() => new ForcedMateSearch(_loadPosition).Solve(fen, maximumMoves, cancellationToken), cancellationToken);

    public void OpenIntroduction()
    {
        if (IsLoading || Profile is null)
            return;

        IsSettingsOpen = false;
        IsIntroductionOpen = true;
        PauseTurn();
        Publish();
    }

    public async Task<bool> DismissIntroductionAsync()
    {
        if (!IsIntroductionOpen || IsDismissingIntroduction || Profile is not { } profile)
            return false;

        IsDismissingIntroduction = true;
        Publish();
        try
        {
            if (!profile.IntroductionSeen)
            {
                await _store.MarkIntroductionSeenAsync(profile.Id);
                LocalProfile updated = profile with { IntroductionSeen = true };
                Profiles = [.. Profiles.Select(item => item.Id == updated.Id ? updated : item)];
                Profile = updated;
            }
        }
        catch (Exception error)
        {
            ReportStorageError("Your introduction preference could not be saved. It may appear again on your next visit.", error);
        }
        finally
        {
            IsDismissingIntroduction = false;
            IsIntroductionOpen = false;
            RunCurrentTurn();
            Publish();
        }

        return true;
    }

    public void SetSettingsOpen(bool open)
    {
        IsSettingsOpen = open;
        if (open)
            PauseTurn();
        else
            RunCurrentTurn();

        Publish();
    }

    public async Task<ComputerEngine> InstallEngineAsync(string id, IProgress<int> progress, CancellationToken cancellationToken)
    {
        if (_installEngine is null || !CanInstallEngine(id))
            throw new InvalidOperationException("Engine download is unavailable.");

        ComputerEngine engine = await _installEngine(id, progress, cancellationToken);
        PublishEngine(engine);
        return engine;
    }

    public async Task<ComputerEngine> AddEngineAsync(string path, CancellationToken cancellationToken)
    {
        if (_registerEngine is null)
            throw new InvalidOperationException("Local engine registration is unavailable.");

        ComputerEngine engine = await _registerEngine(path, cancellationToken);
        PublishEngine(engine);
        return engine;
    }

    private void PublishEngine(ComputerEngine engine)
    {
        int index = _engines.FindIndex(item => item.Id == engine.Id);
        if (index < 0)
            _engines.Add(engine);
        else
            _engines[index] = engine;

        Publish();
    }

    public async Task SaveAppearanceAsync(AppearanceSettings appearance)
    {
        await _store.SaveAppearanceAsync(appearance);
        Appearance = appearance;
        Publish();
    }

    public void Activate()
    {
        _active = true;
        RunCurrentTurn();
    }

    public Task SuspendAsync()
    {
        _active = false;
        PauseTurn();
        CancelGameReview();
        return Task.WhenAll(PersistAsync(), _engineJob, _blunderAlertJob, _reviewFinished, _practiceJob, _drawOfferJob, _destinationJob);
    }

    public void Tick()
    {
        if (CheckFlag() || _clock?.IsRunning != true)
            return;

        ClockChanged?.Invoke(this, EventArgs.Empty);
        if (Stopwatch.GetElapsedTime(_lastCheckpoint) >= TimeSpan.FromSeconds(5))
            _ = PersistAsync();
    }

    public char PieceAt(string square) => _pieces[('8' - square[1]) * 8 + square[0] - 'a'];

    public bool IsCheckedKing(char piece) => _game.IsInCheck && piece == (IsWhiteTurn ? 'K' : 'k');

    public bool CanStartDrag(string square)
        => CanMoveOnBoard && _legalMoves.Any(move => move.Uci.StartsWith(square, StringComparison.Ordinal));

    public void BeginDrag(string square)
    {
        if (!CanStartDrag(square))
            return;

        if (SelectedSquare != square)
            ClearDestinationAnalysis();

        SelectedSquare = square;
        Publish();
    }

    public bool IsDestination(string square)
        => (!IsComputerTurn || IsChoosingComputerMove) && SelectedSquare is { } selected
            && _legalMoves.Any(move => move.Uci.StartsWith(selected, StringComparison.Ordinal)
                && move.Uci.AsSpan(2, 2).SequenceEqual(square));

    public void SelectSquare(string square)
    {
        if (!CanMoveOnBoard || CheckFlag())
            return;

        if (SelectedSquare is { } selected)
        {
            string coordinates = selected + square;
            ChessMove[] candidates = [.. _legalMoves.Where(move => move.Uci.StartsWith(coordinates, StringComparison.Ordinal))];

            if (candidates.Length == 1)
            {
                SubmitPlayerMove(candidates[0]);
                return;
            }

            if (candidates.Length > 1)
            {
                _promotionMoves = candidates;
                Publish();
                return;
            }
        }

        ClearDestinationAnalysis();
        SelectedSquare = SelectedSquare != square
            && _legalMoves.Any(move => move.Uci.StartsWith(square, StringComparison.Ordinal))
            ? square : null;
        Publish();
    }

    public void Promote(char piece)
    {
        foreach (ChessMove move in _promotionMoves)
        {
            if (move.Uci[^1] == piece)
            {
                SubmitPlayerMove(move);
                return;
            }
        }
    }

    public void Cancel()
    {
        if (IsLoading && IsProfilesOpen)
            return;

        if (_guardMove is not null)
        {
            DeclineGuardMove();
            return;
        }

        if (PendingMatchDecision is not null)
            PendingMatchDecision = null;
        else if (IsNewGamePending)
            IsNewGamePending = false;
        else if (IsSavedGamesOpen)
            IsSavedGamesOpen = false;
        else if (IsProfilesOpen)
            IsProfilesOpen = false;
        else if (IsPromotionPending)
            _promotionMoves = [];
        else if (IsComputerMoveRequested && SelectedSquare is null)
        {
            ToggleComputerMoveRequest();
            return;
        }
        else
        {
            ClearDestinationAnalysis();
            SelectedSquare = null;
        }

        RefreshPracticeAnalysis();
        Publish();
    }

    public void RequestNewGame()
    {
        if (IsLoading || Profile is null)
            return;

        ClearCoach();
        ClearBlunderAlert();
        ClearBlunderGuard();
        ClearPracticeAnalysis();
        CancelDrawOffer();
        IsNewGamePending = true;
        Publish();
    }

    public void StartNewGame(GameSettings settings)
    {
        LocalChessGame game = OpenGame(settings.StartingFen);
        PauseTurn();
        _ = PersistAsync();
        _id = Guid.NewGuid();
        _settings = settings;
        _hasStartedGame = true;
        IsHome = false;
        _engineMatchPaused = false;
        if (settings.EngineMatch is not null)
            IsFlipped = false;
        else if (settings.ComputerOpponent)
            IsFlipped = settings.PlayerColor == ChessColor.Black;

        _game = game;
        StartingPosition = game.Position;
        _clock = CreateClock(settings, StartingPosition.SideToMove);
        _played.Clear();
        ResetBoardUi();
        Notice = null;
        _moves.Clear();
        ReadPosition();
        RunCurrentTurn();
        _ = PersistAsync();
        Publish();
    }

    public async Task OpenSavedGamesAsync()
    {
        if (IsLoading || Profile is not { } profile)
            return;

        ClearBlunderGuard();
        IsSavedGamesOpen = true;
        SavedGames = [];
        Publish();
        try
        {
            await PersistAsync();
            IReadOnlyList<ChessGameSave> saves = await _store.ReadUnfinishedAsync(profile.Id);
            if (IsSavedGamesOpen && Profile?.Id == profile.Id)
                SavedGames = saves;
        }
        catch (Exception error)
        {
            ReportStorageError("Saved games could not be loaded.", error);
        }

        Publish();
    }

    public void ResumeGame(ChessGameSave saved)
    {
        if (!IsSavedGamesOpen || IsLoading || !SavedGames.Any(game => game.Id == saved.Id))
            return;

        ResumeSavedGame(saved);
    }

    private void ResumeSavedGame(ChessGameSave saved)
    {
        if (saved.Id == _id)
        {
            ContinueGame();
            return;
        }

        PauseTurn();
        _ = PersistAsync();
        try
        {
            Restore(saved);
            IsHome = false;
            Notice = null;
            _ = PersistAsync();
        }
        catch (Exception error)
        {
            ReportStorageError("This game could not be resumed.", error);
            IsSavedGamesOpen = false;
        }

        RunCurrentTurn();
        Publish();
    }

    public void OpenProfiles()
    {
        if (IsLoading || Profile is null)
            return;

        ProfileError = null;
        ClearBlunderGuard();
        IsProfilesOpen = true;
        Publish();
    }

    public async Task SaveProfileAvatarAsync(Guid profileId, ProfileAvatar avatar)
    {
        await _store.SaveProfileAvatarAsync(profileId, avatar);
        Profiles = [.. Profiles.Select(profile => profile.Id == profileId ? profile with { Avatar = avatar } : profile)];
        if (Profile is { } active && active.Id == profileId)
            Profile = active with { Avatar = avatar };

        Publish();
    }

    public async Task SaveCustomOpponentAsync(StockfishOpponent opponent)
    {
        if (Profile is not { } profile)
            throw new InvalidOperationException("The active profile is missing.");

        await _store.SaveCustomOpponentAsync(profile.Id, opponent);
        if (Profile?.Id == profile.Id)
        {
            CustomOpponents = [.. CustomOpponents.Where(item => item.Id != opponent.Id).Append(opponent)
                .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)];
        }
    }

    public Task CreateProfileAsync(string name) => SwitchProfileAsync(async () =>
    {
        LocalProfile profile = await _store.CreateProfileAsync(name);
        Profiles = [.. Profiles.Append(profile).OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)];
        return profile;
    });

    public Task SelectProfileAsync(LocalProfile profile)
    {
        if (profile.Id != Profile?.Id)
            return SwitchProfileAsync(() => Task.FromResult(profile));

        Cancel();
        return Task.CompletedTask;
    }

    private async Task SwitchProfileAsync(Func<Task<LocalProfile>> select)
    {
        if (IsLoading || !IsProfilesOpen)
            return;

        IsLoading = true;
        ProfileError = null;
        PauseTurn();
        Publish();
        try
        {
            if (!await PersistAsync())
            {
                ProfileError = "The current game could not be saved. Your profile has not changed.";
                return;
            }

            LocalProfile selected = await select();
            IReadOnlyList<ChessGameSave> saves = await _store.ReadUnfinishedAsync(selected.Id);
            IReadOnlyList<StockfishOpponent> opponents = await _store.ReadCustomOpponentsAsync(selected.Id);
            await _store.SelectProfileAsync(selected.Id);

            Profile = selected;
            SavedGames = saves;
            CustomOpponents = opponents;
            ResetSessionForProfile();
            IsHome = true;
            if ((saves.Count > 0 ? saves[0] : null) is { } latest)
            {
                try
                {
                    Restore(latest);
                }
                catch (Exception error)
                {
                    ReportStorageError("The most recent game could not be resumed. Other saved games are available.", error);
                }
            }
        }
        catch (ArgumentException error)
        {
            ProfileError = error.Message.Split('\n', 2)[0].TrimEnd();
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            ProfileError = "The profile could not be opened.";
        }
        finally
        {
            IsLoading = false;
            RunCurrentTurn();
            Publish();
        }
    }

    public void Flip()
    {
        IsFlipped = !IsFlipped;
        _ = PersistAsync();
        Publish();
    }

    public void RetryComputer()
    {
        _engineFailed = false;
        Notice = null;
        RunCurrentTurn();
        Publish();
    }

    public void ToggleEngineMatchPause()
    {
        if (!CanPauseEngineMatch)
            return;

        _engineMatchPaused = !_engineMatchPaused;
        if (_engineMatchPaused)
            PauseTurn();
        else
            RunCurrentTurn();

        _ = PersistAsync();
        Publish();
    }

    public ComputerEngine? FindEngine(string id) => Engines.FirstOrDefault(engine => engine.Id == id);

    public string DescribeGameMode(GameSettings settings)
    {
        string description = DescribeOpponent(settings);
        if (settings.Rules == PlayRules.Rated && settings.RatedMatch is { } rated)
            description = $"{description} · {Translate("RatingPoolRated", Translate($"RatingPool{rated.Pool}"))}";
        string? startName = settings.Chess960Index is int index ? $"Chess960 #{index}"
            : ChessPosition.HasChess960CastlingRights(settings.StartingFen) ? "Chess960"
            : settings.Odds is { } odds ? DescribeOdds(odds) : OpeningPosition.Find(settings.OpeningId)?.Name;
        return settings.StartingFen is null ? description : $"{startName ?? Translate("CustomPosition")} · {description}";
    }

    private string DescribeOpponent(GameSettings settings)
    {
        if (settings.EngineMatch is { } match)
            return $"{EngineName(match.WhiteEngineId)} vs {EngineName(match.BlackEngineId)}";

        string name = settings.StockfishElo is { } elo
            ? $"Stockfish · {elo.TargetElo} Elo"
            : settings.ResolveOpponent()?.Name ?? DescribeComputerEngine(settings);
        return settings.ComputerOpponent ? Translate("OpponentAndColor", name, SideName(settings.PlayerColor)) : Translate("LocalTwoPlayer");
    }

    public string DescribeComputerEngine(GameSettings settings) => settings.ComputerEngineId is { } id
        ? FindEngine(id)?.Name ?? Translate("EngineUnavailable") : "Stockfish";

    private ComputerEngine? FindMatchEngine(string id) => FindEngineForPosition(id, _settings.StartingFen);

    private ComputerEngine? FindEngineForPosition(string id, string? fen)
    {
        ComputerEngine? engine = FindEngine(id);
        return fen is null ? engine : engine?.FromPosition?.Invoke(fen);
    }

    public OpeningStart ReadOpeningStart(OpeningPosition opening) => opening.CreateStart(_createBoard);

    public string ValidateCustomStart(string fen) => OpenGame(fen).Position.Fen;

    private LocalChessGame OpenGame(string? fen)
    {
        if (fen is null)
            return new(_createBoard());

        ChessPosition position = OpenAnalysisFen(fen).ReadSetup();
        LocalChessGame game = new(_loadPosition(position.Fen));
        if (game.Outcome is not null)
            throw new FormatException("Choose a position in which the game is still in play.");

        return game;
    }

    public string EngineName(string id) => FindEngine(id)?.Name ?? (id == ComputerEngine.StockfishId ? "Stockfish" : id);

    public void ClaimDraw()
    {
        if (CheckFlag() || !_game.TryClaimDraw(DrawClaim.ThreefoldRepetition) && !_game.TryClaimDraw(DrawClaim.FiftyMoves))
            return;

        SelectedSquare = null;
        _legalMoves = [];
        PauseTurn();
        PlayOutcomeSound();
        _ = PersistAsync();
        Publish();
    }

    private void Play(ChessMove move)
    {
        if (!_legalMoves.Contains(move))
            return;

        bool wasRunning = _clock?.IsRunning == true;
        _clock?.Pause();
        if (CheckFlag())
            return;

        bool humanMove = !IsComputerTurn;
        if (!_game.TryPlay(move))
        {
            if (wasRunning)
                _clock?.Start();

            return;
        }

        ClearCoach();
        ClearPracticeAnalysis();
        CancelDrawOffer();
        if (humanMove)
            ClearBlunderAlert();
        else
            ClearComputerMoveRequest();

        _clock?.CompleteTurn();
        _played.Add(move.Uci);
        string notation = _game.LastMoveNotation ?? move.Uci;
        _moves.Add(notation);
        PlayMoveSound(move, notation);
        LastMove = move;
        SelectedSquare = null;
        _promotionMoves = [];
        ReadPosition();
        if (IsFinished)
        {
            PendingMatchDecision = null;
            PauseTurn(keepBlunderAlert: !humanMove);
        }
        else if (humanMove && BlunderAlertsEnabled && BlunderAnalysis is { } analyze)
        {
            _blunderAlertJob = CheckForBlunderAsync(analyze, [.. _played], _moves[^1], _blunderAlertJob);
        }

        _ = PersistAsync();
        RunCurrentTurn();
        Publish();
    }

    private bool CheckFlag()
    {
        if (IsFinished || _clock?.HasFlagged != true || !_game.FlagOnTime(_clock.Turn))
            return false;

        SelectedSquare = null;
        _promotionMoves = [];
        _legalMoves = [];
        PendingMatchDecision = null;
        PauseTurn();
        PlayOutcomeSound();
        _ = PersistAsync();
        Publish();
        return true;
    }

    private void RunCurrentTurn()
    {
        if (!_active || Profile is null || IsHome || IsLoading || IsSettingsOpen || IsIntroductionOpen || IsFinished || _engineFailed || _engineMatchPaused || CheckFlag())
            return;

        ComputerEngine? engine = IsComputerTurn ? TurnEngine : null;
        if (IsComputerTurn && engine is null)
        {
            FailComputer(null);
            return;
        }

        _clock?.Start();
        RefreshPracticeAnalysis();
        if (engine is not null && _search is null && !IsChoosingComputerMove)
            _engineJob = PlayComputerAsync(engine, _engineJob);
    }

    private async Task PlayComputerAsync(ComputerEngine engine, Task previousJob)
    {
        using CancellationTokenSource search = new();
        _search = search;
        try
        {
            await previousJob;
            search.Token.ThrowIfCancellationRequested();
            if (_settings.EngineMatch is not null && _clock is null)
                await Task.Delay(TimeSpan.FromMilliseconds(600), search.Token);

            string reply = await FindComputerMoveAsync(engine, [.. _played], search.Token);
            if (_search != search || search.IsCancellationRequested)
                return;

            ChessMove move = new(reply);
            if (!_legalMoves.Contains(move))
                throw new InvalidDataException($"The engine returned an illegal move: {reply}.");

            _search = null;
            Play(move);
        }
        catch (Exception error)
        {
            if (_search == search && !search.IsCancellationRequested)
            {
                Debug.WriteLine(error);
                FailComputer(engine, error is NotSupportedException ? error.Message : null);
            }
        }
        finally
        {
            if (_search == search)
                _search = null;
        }
    }

    private async Task<string> FindComputerMoveAsync(ComputerEngine engine, string[] moves, CancellationToken cancellationToken)
    {
        if (_settings.StockfishElo is { } elo)
        {
            if (elo.Version != 1 || !StockfishEloSettings.IsSelectable(elo.TargetElo) || engine.EloControl is not { } eloControl)
                throw new InvalidOperationException("The saved Stockfish strength is unavailable.");

            return _settings.ComputerThinkSeconds is int eloSeconds
                ? (await SearchTimedAsync(engine, moves, new(eloSeconds, 12, Elo: elo.TargetElo), cancellationToken)).BestMove
                : await eloControl.FindMove(moves, elo.TargetElo, cancellationToken);
        }

        if (_settings.OpponentId is null)
            return _settings.ComputerThinkSeconds is int plainSeconds
                ? (await SearchTimedAsync(engine, moves, new(plainSeconds, 8), cancellationToken)).BestMove
                : await engine.FindMove(moves, cancellationToken);

        StockfishOpponent opponent = Opponent ?? throw new InvalidOperationException("The selected Stockfish opponent is unavailable.");
        if (_settings.OpponentVersion == 0 && opponent.LegacySkillLevel is { } skill && engine.FindMoveAtSkill is { } findMove)
            return _settings.ComputerThinkSeconds is int skillSeconds
                ? (await SearchTimedAsync(engine, moves, new(skillSeconds, 12, Skill: skill), cancellationToken)).BestMove
                : await findMove(moves, skill, cancellationToken);

        if (_settings.OpponentVersion != StockfishOpponent.CurrentVersion || engine.FindCandidates is not { } findCandidates)
            throw new InvalidOperationException("The saved opponent configuration is unavailable.");

        char[] pieces = _pieces;
        IReadOnlyList<ChessMove> legalMoves = _legalMoves;
        string? practiceFen = IsPractice ? _game.Position.Fen : null;
        ComputerMoveCandidates search = _settings.ComputerThinkSeconds is int personalitySeconds
            ? await SearchTimedAsync(engine, moves, new(personalitySeconds, opponent.Depth, opponent.CandidateCount), cancellationToken)
            : await findCandidates(moves, opponent.Depth, opponent.CandidateCount, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return PersonalityMoveSelector.Choose(opponent, search, pieces, legalMoves, Random.Shared,
            practiceFen is null ? null : GivesCheck);

        bool GivesCheck(string move)
        {
            IChessGame board = _loadPosition(practiceFen!);
            return board.TryPlay(new(move)) && board.IsInCheck;
        }
    }

    private static Task<ComputerMoveCandidates> SearchTimedAsync(ComputerEngine engine, string[] moves,
        ComputerSearchLimit limit, CancellationToken cancellationToken)
    {
        if (limit.Seconds is < 1 or > ComputerSearchLimit.MaximumSeconds || engine.FindTimedMove is not { } findTimed)
            throw new NotSupportedException(Translate("NewGameEngineTimeLimitUnavailable"));

        return findTimed(moves, limit, cancellationToken);
    }

    private void FailComputer(ComputerEngine? engine, string? message = null)
    {
        _engineFailed = true;
        _clock?.Pause();
        Notice = message ?? (engine is null ? $"The engine for {TurnName} is unavailable on this device."
            : $"{Opponent?.Name ?? engine.Name} could not move. Select Retry engine to try again.");
        _ = PersistAsync();
        Publish();
    }

    private void PauseTurn(bool keepBlunderAlert = false)
    {
        ClearCoach();
        ClearPracticeAnalysis();
        CancelDrawOffer();
        ClearBlunderGuard();
        if (!keepBlunderAlert)
            ClearBlunderAlert();

        _clock?.Pause();
        ClearComputerMoveRequest();
        CancelComputerSearch();
    }

    private void CancelComputerSearch()
    {
        CancellationTokenSource? previous = _search;
        _search = null;
        previous?.Cancel();
    }

    private void Restore(ChessGameSave saved)
    {
        LocalChessGame restored = ReplaySavedGame(saved, out ChessPosition startingPosition, out List<string> notation);

        ChessClock? restoredClock = CreateClock(saved.Settings, restored.Position.SideToMove, saved.Clock);
        _game = restored;
        StartingPosition = startingPosition;
        _id = saved.Id;
        _hasStartedGame = true;
        _settings = saved.Settings;
        _engineMatchPaused = saved.EngineMatchPaused && _settings.EngineMatch is not null;
        _clock = restoredClock;
        IsFlipped = saved.Flipped;
        ResetBoardUi();
        _played.Clear();
        _played.AddRange(saved.Moves);
        _moves.Clear();
        _moves.AddRange(notation);
        if (_played.Count > 0)
            LastMove = new ChessMove(_played[^1]);

        ReadPosition();
    }

    private LocalChessGame ReplaySavedGame(ChessGameSave saved, out ChessPosition startingPosition, out List<string> notation)
    {
        LocalChessGame restored = OpenGame(saved.Settings.StartingFen);
        startingPosition = restored.Position;
        notation = [];
        foreach (string uci in saved.Moves)
        {
            if (!restored.TryPlay(new ChessMove(uci)))
                throw new InvalidDataException("The saved game contains an illegal move.");

            notation.Add(restored.LastMoveNotation ?? uci);
        }

        return restored;
    }

    private void ResetBoardUi()
    {
        CompletedRatingChange = null;
        PendingMatchDecision = null;
        IsSavedGamesOpen = false;
        IsNewGamePending = false;
        IsProfilesOpen = false;
        _engineFailed = false;
        SelectedSquare = null;
        LastMove = null;
        _promotionMoves = [];
    }

    private void ResetSessionForProfile()
    {
        _game = new(_createBoard());
        StartingPosition = _game.Position;
        _id = Guid.NewGuid();
        _settings = new(ChessTimeControl.Untimed, false);
        _hasStartedGame = false;
        _engineMatchPaused = false;
        _clock = null;
        _played.Clear();
        _moves.Clear();
        IsFlipped = false;
        Notice = null;
        ResetBoardUi();
        ReadPosition();
    }

    private async Task<bool> PersistAsync()
    {
        if (_restoringBackup || Profile is not { } profile || !_hasStartedGame)
        {
            return true;
        }

        _lastCheckpoint = Stopwatch.GetTimestamp();
        ChessGameSave save = new(_id, DateTimeOffset.UtcNow, _settings, [.. _played],
            _clock?.Reading, _game.Outcome, IsFlipped, _engineMatchPaused);
        try
        {
            await _store.SaveAsync(profile.Id, save);
            await RefreshCompletedRatingAsync(profile.Id, save);
            return true;
        }
        catch (Exception error)
        {
            ReportStorageError("The game could not be saved.", error);
            Publish();
            return false;
        }
    }

    private void ReportStorageError(string message, Exception error)
    {
        Debug.WriteLine(error);
        Notice = message;
    }

    private static ChessClock? CreateClock(GameSettings settings, ChessColor turn, ClockReading? reading = null)
        => settings.TimeControl == ChessTimeControl.Untimed
            ? null : new ChessClock(settings.TimeControl, turn, reading, custom: settings.CustomClock,
                other: settings.ComputerClock, primaryColor: settings.PlayerColor);

    private void ReadPosition()
    {
        ChessPosition position = _game.Position;
        _turn = position.SideToMove;
        _pieces = position.ReadPieces();
        _boardVision = null;
        PositionRevision++;

        _legalMoves = _game.GetLegalMoves();
    }

    private void Publish() => Changed?.Invoke(this, EventArgs.Empty);

    #endregion
}
