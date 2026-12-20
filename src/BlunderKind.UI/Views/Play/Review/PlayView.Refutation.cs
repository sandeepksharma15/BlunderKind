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
    private RefutationPractice? _refutation;
    private CancellationTokenSource? _refutationSearch;
    private bool _refutationCanRetry;

    private bool CanSubmitRefutationMove => _refutation is { IsOpponentTurn: false, Outcome: null }
        && _refutationSearch is null && _practicePromotions.Length == 0;

    private void ClearRefutation()
    {
        CancellationTokenSource? search = _refutationSearch;
        _refutationSearch = null;
        _refutation = null;
        _refutationCanRetry = false;
        search?.Cancel();
        ReviewPage.RefutationOptions.IsVisible = ReviewPage.PlayRefutationButton.IsVisible = false;
    }

    private async void PlayRefutation_Click(object? sender, RoutedEventArgs e)
    {
        if (_reviewGame is not { } game || _reviewIndex < 0)
            return;

        ReviewMistake mistake = _reviewMistakes[_reviewIndex];
        ResetReviewPractice();
        try
        {
            _refutation = Model.CreateRefutationPractice(game, mistake, AnalysisAt(mistake.Ply));
        }
        catch (Exception error) when (error is InvalidDataException or FormatException or ArgumentException)
        {
            Debug.WriteLine(error);
            ShowMistake(_reviewIndex);
            ReviewPage.ReviewStatus.Text = Translate("RefutationUnavailable");
            return;
        }

        ReviewPage.ReviewCount.Text = Translate("RefutationPosition", mistake.Before.FullmoveNumber, mistake.PlayedNotation);
        if (Bounds.Width < 760)
            ReviewPage.Offset = default;
        await ContinueRefutationAsync(_refutation);
    }

    private async void RetryRefutation_Click(object? sender, RoutedEventArgs e)
    {
        if (_refutation is { } practice && _refutationSearch is null)
            await ContinueRefutationAsync(practice);
    }

    private void RefreshRefutationButtons()
    {
        ReviewPage.PlayRefutationButton.IsVisible = _refutation is null && _mistakePractice is null
            && _reviewGame is not null && _reviewIndex >= 0
            && (Model.HasReviewEngine || AnalysisAt(_reviewMistakes[_reviewIndex].Ply) is { Refutation.Length: > 0 });
        ReviewPage.RefutationOptions.IsVisible = _refutation is not null;
        ReviewPage.RetryRefutationButton.IsVisible = _refutationCanRetry;
    }

    private async Task ContinueRefutationAsync(RefutationPractice practice)
    {
        if (_reviewGame is not { } game)
            return;

        using CancellationTokenSource search = new(TimeSpan.FromSeconds(5));
        _refutationSearch = search;
        _refutationCanRetry = false;
        ReviewPage.ReviewPracticeStatus.Text = Translate(practice.IsOpponentTurn ? "RefutationOpponentThinking" : "RefutationEvaluating");
        ReviewPage.RefutationEvaluation.IsVisible = false;
        RefreshReviewPractice();

        ComputerMoveCandidate? evaluation = null;
        int depth = _finishedReview is { Depth: > 0 } review ? review.Depth : GameReview.DefaultDepth;
        try
        {
            if (practice.Outcome is null && practice.IsOpponentTurn
                && (practice.RecordedMove is not { } recorded || !practice.TryPlay(recorded)))
            {
                ComputerMoveCandidates? reply = await Model.AnalyzeRefutationAsync(game, practice, depth, search.Token);
                if (_refutationSearch != search)
                    return;

                if (reply is not null)
                    practice.TryPlay(reply.BestMove);
            }

            if (practice.Outcome is null && !practice.IsOpponentTurn)
            {
                ComputerMoveCandidates? result = await Model.AnalyzeRefutationAsync(game, practice, depth, search.Token);
                evaluation = result?.Candidates.FirstOrDefault(candidate => candidate.Move == result.BestMove);
            }
        }
        catch (OperationCanceledException) when (search.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
        }

        // Reset and Back discard the old board and its pending search.
        if (_refutationSearch != search)
            return;

        _refutationSearch = null;
        _refutationCanRetry = practice.Outcome is null && practice.IsOpponentTurn && Model.HasReviewEngine;
        ReviewPage.ReviewPracticeStatus.Text = PlayBoardViewModel.DescribeOutcome(practice.Outcome)
            ?? Translate(practice.IsOpponentTurn ? "RefutationUnavailable" : "RefutationYourTurn");
        ReviewPage.RefutationEvaluation.Text = evaluation is not null
            ? FormatEvaluation(evaluation, practice.Position.SideToMove == ChessColor.White) : Translate("RefutationNoEvaluation");
        ReviewPage.RefutationEvaluation.IsVisible = practice.Outcome is null && !practice.IsOpponentTurn;
        RefreshReviewPractice();
        Dispatcher.UIThread.Post(() =>
        {
            if (_refutation == practice && CanSubmitRefutationMove && ReviewPage.IsVisible)
                _reviewSquares[0].Button.Focus();
        }, DispatcherPriority.Loaded);
    }
}
