using System.Diagnostics;
using BlunderKind.Application;
using BlunderKind.Domain;

namespace BlunderKind.UI;

internal enum MatchDecision
{
    Draw,
    Resign
}

internal sealed partial class PlayBoardViewModel
{
    private CancellationTokenSource? _coachSearch;

    public bool IsPractice => _settings.Rules == PlayRules.Practice && _settings.EngineMatch is null;

    public bool ShowLegalMarkers => IsPractice && _settings.LegalMarkersEnabled;

    public bool IsComputerMoveRequested { get; private set; }

    public bool IsChoosingComputerMove => IsComputerMoveRequested && IsComputerTurn;

    public bool CanRequestComputerMove => IsPractice && _settings.ComputerOpponent && IsMatchActionAvailable
        && PendingMatchDecision is null && !_engineFailed && TurnEngine is not null;

    public bool CanAskCoach => IsPractice && CanUseBoard && _coachSearch is null && _legalMoves.Count > 0;

    public bool CanAskAdvice => CanAskCoach && CanPlayComputer;

    public string? CoachMessage { get; private set; }

    public ChessMove? CoachMove { get; private set; }

    public bool ShowCoachDestination { get; private set; }

    public MatchDecision? PendingMatchDecision { get; private set; }

    public bool CanOfferDraw => IsMatchActionAvailable && _settings.EngineMatch is null
        && (!_settings.ComputerOpponent || (!IsComputerTurn && _drawOfferSearch is null));

    public bool CanResign => IsMatchActionAvailable && _settings.EngineMatch is null;

    public bool CanTakeBack => IsUntimedPractice && _played.Count >= TakeBackPlyCount;

    public bool CanSwapSides => IsUntimedPractice && _settings.ComputerOpponent;

    private bool IsMatchActionAvailable => Profile is not null && !IsHome && !IsLoading && !IsFinished
        && _guardMove is null && !IsPromotionPending && !IsNewGamePending && !IsSavedGamesOpen && !IsProfilesOpen
        && !IsSettingsOpen && !IsIntroductionOpen;

    private bool IsUntimedPractice => IsPractice && IsMatchActionAvailable
        && PendingMatchDecision is null && _settings.TimeControl == ChessTimeControl.Untimed;

    private int TakeBackPlyCount => _settings.ComputerOpponent && !IsComputerTurn ? 2 : 1;

    public void ToggleComputerMoveRequest()
    {
        if (!CanRequestComputerMove || CheckFlag())
            return;

        if (IsComputerMoveRequested)
        {
            ClearComputerMoveRequest();
            RunCurrentTurn();
        }
        else
        {
            IsComputerMoveRequested = true;
            if (IsChoosingComputerMove)
                CancelComputerSearch();
        }

        Publish();
    }

    private void ClearComputerMoveRequest()
    {
        if (IsChoosingComputerMove)
        {
            SelectedSquare = null;
            _promotionMoves = [];
        }

        IsComputerMoveRequested = false;
    }

    public void SetLegalMarkers(bool enabled)
    {
        if (!IsPractice)
            return;

        if (_settings.LegalMarkersEnabled == enabled)
            return;

        _settings = _settings with { LegalMarkersEnabled = enabled };
        _ = PersistAsync();
        Publish();
    }

    public async Task AskCoachAsync(bool showMove)
    {
        if (!CanAskCoach || (showMove && !CanAskAdvice) || CheckFlag())
            return;

        using CancellationTokenSource search = new();
        _coachSearch = search;
        CoachMove = null;
        CoachMessage = "Looking at the position…";
        Publish();
        try
        {
            ComputerEngine? engine = FindMatchEngine(ComputerEngine.StockfishId);
            ChessMove move = engine is null ? _legalMoves[0] : new(await engine.FindMove([.. _played], search.Token));
            if (_coachSearch != search)
                return;

            if (!_legalMoves.Contains(move))
                throw new InvalidDataException("The coach returned an illegal move.");

            IChessGame preview = _loadPosition(_game.Position.Fen);
            string notation = preview.TryPlay(move) ? preview.LastMoveNotation ?? move.Uci : move.Uci;
            CoachMove = move;
            ShowCoachDestination = showMove;
            CoachMessage = showMove ? $"Stockfish suggests {notation}."
                : $"Look at the piece on {move.Uci[..2]}.";
        }
        catch (Exception error)
        {
            if (!search.IsCancellationRequested)
            {
                Debug.WriteLine(error);
                CoachMessage = "The coach could not find a suggestion. Try again.";
            }
        }
        finally
        {
            if (_coachSearch == search)
            {
                _coachSearch = null;
                Publish();
            }
        }
    }

    public void RequestMatchDecision(MatchDecision decision)
    {
        if (PendingMatchDecision is not null || (decision == MatchDecision.Draw ? !CanOfferDraw : !CanResign) || CheckFlag())
            return;

        ClearCoach();
        ClearPracticeAnalysis();
        PendingMatchDecision = decision;
        Publish();
    }

    public void ConfirmMatchDecision()
    {
        MatchDecision? decision = PendingMatchDecision;
        PendingMatchDecision = null;
        if (CheckFlag())
            return;

        if (decision == MatchDecision.Draw && _settings.ComputerOpponent && CanOfferDraw)
        {
            _drawOfferJob = EvaluateDrawOfferAsync(_drawOfferJob);
            RefreshPracticeAnalysis();
            Publish();
            return;
        }

        ChessColor side = _settings.ComputerOpponent ? _settings.PlayerColor : _turn;
        bool ended = decision switch
        {
            MatchDecision.Draw when CanOfferDraw => _game.TryAgreeDraw(),
            MatchDecision.Resign when CanResign => _game.TryResign(side),
            _ => false
        };
        if (ended)
            CompleteMatchDecision();

        Publish();
    }

    private void CompleteMatchDecision()
    {
        PauseTurn();
        PlayOutcomeSound();
        SelectedSquare = null;
        _promotionMoves = [];
        _legalMoves = [];
        _ = PersistAsync();
    }

    public void TakeBack()
    {
        if (!CanTakeBack)
            return;

        string[] moves = [.. _played.Take(_played.Count - TakeBackPlyCount)];
        PauseTurn();
        Restore(new(_id, DateTimeOffset.UtcNow, _settings, moves, null, null, IsFlipped));
        RunCurrentTurn();
        _ = PersistAsync();
        Publish();
    }

    public void SwapSides()
    {
        if (!CanSwapSides)
            return;

        PauseTurn();
        ChessColor player = _settings.PlayerColor == ChessColor.White ? ChessColor.Black : ChessColor.White;
        _settings = _settings with { PlayerColor = player };
        IsFlipped = player == ChessColor.Black;
        _engineFailed = false;
        Notice = null;
        SelectedSquare = null;
        RunCurrentTurn();
        _ = PersistAsync();
        Publish();
    }

    private void ClearCoach()
    {
        ClearDestinationAnalysis();
        CancellationTokenSource? search = _coachSearch;
        _coachSearch = null;
        search?.Cancel();
        CoachMessage = null;
        CoachMove = null;
    }
}
