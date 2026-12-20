using System.Diagnostics;
using Avalonia.Interactivity;
using Avalonia.Threading;
using BlunderKind.Application;
using BlunderKind.Domain;
using BlunderKind.Training;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private CancellationTokenSource? _betterMoveSearch;
    private bool _betterMoveSession;
    private int _betterMoveFailures;

    private bool CanSubmitReviewMove => _mistakePractice is { Attempt: null } && _practicePromotions.Length == 0
        && _betterMoveSearch is null && !(_betterMoveSession && _reviewRevealed);

    private string? BetterMoveHintSquare => _betterMoveSession && !_reviewRevealed && _betterMoveFailures >= 2
        && _reviewIndex >= 0 ? _reviewMistakes[_reviewIndex].Better[..2] : null;

    private void ResetBetterMoveSession()
    {
        CancellationTokenSource? search = _betterMoveSearch;
        _betterMoveSearch = null;
        search?.Cancel();
        _betterMoveSession = false;
        _betterMoveFailures = 0;
    }

    private int FindTurningPoint(int start)
    {
        for (int index = start; index < _reviewMistakes.Length; index++)
        {
            if (AnalysisAt(_reviewMistakes[index].Ply) is { Grade: >= ReviewMoveGrade.Mistake })
                return index;
        }

        return -1;
    }

    private void FindBetterMoves_Click(object? sender, RoutedEventArgs e)
    {
        int index = FindTurningPoint(0);
        if (index >= 0)
            StartTurningPoint(index);
    }

    private void BetterMoveContinue_Click(object? sender, RoutedEventArgs e)
    {
        if (!_betterMoveSession || !_reviewRevealed)
            return;

        int next = FindTurningPoint(_reviewIndex + 1);
        if (next >= 0)
            StartTurningPoint(next);
        else
            ShowMistake(_reviewIndex);
    }

    private void StartTurningPoint(int index)
    {
        ShowMistake(index);
        _betterMoveSession = true;
        OpenBetterMoveAttempt(Translate("BetterMovePrompt"));
        if (Bounds.Width < 760)
            ReviewPage.Offset = default;
    }

    private void OpenBetterMoveAttempt(string message)
    {
        _mistakePractice = Model.CreateMistakePractice(_reviewMistakes[_reviewIndex]);
        _reviewPosition = ReviewPosition.Before;
        ReviewPage.ReviewPracticeStatus.Text = message;
        RefreshReviewPractice();
        MistakePractice attempt = _mistakePractice;
        Dispatcher.UIThread.Post(() =>
        {
            if (_mistakePractice == attempt && ReviewPage.IsVisible && CanSubmitReviewMove)
                _reviewSquares[0].Button.Focus();
        }, DispatcherPriority.Loaded);
    }

    private async Task AssessBetterMoveAttemptAsync(MistakePractice practice, ReviewMistake mistake, ChessMove move)
    {
        if (AnalysisAt(mistake.Ply) is not { } analysis || _finishedReview is not { } review)
            return;

        using CancellationTokenSource search = new(TimeSpan.FromSeconds(5));
        _betterMoveSearch = search;
        ReviewPage.ReviewPracticeStatus.Text = Translate("BetterMoveChecking");
        RefreshReviewPractice();
        bool? accepted = null;
        try
        {
            accepted = await Model.AssessBetterMoveAsync(mistake, analysis, move, review.Depth, search.Token);
        }
        catch (OperationCanceledException) when (search.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
        }

        // Navigation cancels the search. A late result belongs to the former board.
        if (_betterMoveSearch != search)
            return;

        _betterMoveSearch = null;
        if (accepted == true)
        {
            RevealBetterMove(Translate("BetterMoveSolved", practice.AttemptNotation!));
            return;
        }

        if (accepted == false)
            _betterMoveFailures++;
        OpenBetterMoveAttempt(accepted == false ? Translate("BetterMoveTryAgain", practice.AttemptNotation!)
            : Translate("BetterMoveScoreUnavailable"));
    }

    private void RevealBetterMove(string message)
    {
        if (_reviewRevealed || _reviewIndex < 0 || AnalysisAt(_reviewMistakes[_reviewIndex].Ply) is not { } analysis)
            return;

        CancellationTokenSource? search = _betterMoveSearch;
        _betterMoveSearch = null;
        search?.Cancel();
        _reviewRevealed = true;
        _practiceSource = null;
        _practicePromotions = [];
        ReviewMistake mistake = _reviewMistakes[_reviewIndex];
        _mistakePractice = Model.CreateMistakePractice(mistake);
        ReviewPage.ReviewPracticeStatus.Text = message;
        ReviewPage.BetterMoveHint.Text = Translate("BetterMoveSolutionLine", Model.DescribeReviewSolution(mistake, analysis));
        RefreshReviewPractice();
        ReviewPage.BetterMoveContinueButton.Focus();
    }

    private void RefreshBetterMoveButtons()
    {
        ReviewPage.FindBetterMovesButton.IsVisible = _mistakePractice is null && _refutation is null && FindTurningPoint(0) >= 0;
        ReviewPage.BetterMoveContinueButton.IsVisible = _betterMoveSession && _reviewRevealed;
        ReviewPage.BetterMoveHint.IsVisible = _betterMoveSession && (_reviewRevealed || _betterMoveFailures > 0);
        if (!_betterMoveSession)
            return;

        ReviewMistake mistake = _reviewMistakes[_reviewIndex];
        ReviewPage.ReviewCount.Text = Translate("ReviewMoveAndSide", mistake.Before.FullmoveNumber, ColorName(mistake.Before.SideToMove));
        if (_reviewRevealed)
        {
            ReviewPage.BetterMoveContinueButton.Content = Translate(FindTurningPoint(_reviewIndex + 1) >= 0
                ? "BetterMoveNextPosition" : "BetterMoveFinish");
            return;
        }

        ReviewPage.BetterMoveHint.Text = _betterMoveFailures switch
        {
            >= 3 => Translate("BetterMoveRevealHint"),
            2 => Translate("BetterMovePieceHint", BetterMoveHintSquare!),
            1 => Translate(AnalysisAt(mistake.Ply)?.Motif switch
            {
                ReviewMotif.AllowedMate => "BetterMoveDefenseHint",
                ReviewMotif.MissedMate => "BetterMoveMateHint",
                ReviewMotif.HangingPiece => "BetterMoveMaterialHint",
                _ => "BetterMoveGeneralHint"
            }),
            _ => null
        };
    }
}
