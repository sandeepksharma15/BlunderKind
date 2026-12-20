using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using BlunderKind.Application;
using BlunderKind.Domain;
using BlunderKind.Training;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private MistakePractice? _mistakePractice;
    private string? _practiceSource;
    private ChessMove[] _practicePromotions = [];
    private bool _reviewRevealed;

    private void ResetReviewPractice()
    {
        ResetBetterMoveSession();
        ClearRefutation();
        _mistakePractice = null;
        _practiceSource = null;
        _practicePromotions = [];
        _reviewRevealed = false;
    }

    private void StartReviewPractice_Click(object? sender, RoutedEventArgs e)
    {
        StartReviewPractice();
    }

    private void StartReviewPractice()
    {
        ResetReviewPractice();
        _reviewPosition = ReviewPosition.Before;
        _mistakePractice = Model.CreateMistakePractice(_reviewMistakes[_reviewIndex]);
        ReviewPage.ReviewPracticeStatus.Text = Translate("SelectPieceAndDestination");
        RefreshReviewPractice();

        if (Bounds.Width < 760)
            ReviewPage.Offset = default;

        // Wait for layout before moving keyboard focus onto the playable board.
        Dispatcher.UIThread.Post(() =>
        {
            if (_mistakePractice is { Attempt: null } && ReviewPage.IsVisible)
                _reviewSquares[0].Button.Focus();
        }, DispatcherPriority.Loaded);
    }

    private void RevealReviewMove_Click(object? sender, RoutedEventArgs e)
    {
        if (_betterMoveSession)
        {
            RevealBetterMove(Translate("BetterMoveRevealed"));
            return;
        }

        ResetReviewPractice();
        _reviewRevealed = true;
        _reviewPosition = ReviewPosition.Better;
        ReviewPage.ReviewBetterMove.Text = Translate("ReviewBetterMove", _reviewMistakes[_reviewIndex].BetterNotation);
        RefreshReviewPractice();
        ReviewPage.ReviewBetterButton.Focus();
    }

    private async void ReviewSquare_Click(object? sender, RoutedEventArgs e)
    {
        if ((!CanSubmitReviewMove && !CanSubmitRefutationMove) || sender is not Button { Tag: int index })
        {
            return;
        }

        IReadOnlyList<ChessMove> legal = _refutation?.LegalMoves ?? _mistakePractice!.LegalMoves;
        string target = _reviewSquares[index].Name;
        if (_practiceSource is { } source)
        {
            string coordinates = source + target;
            ChessMove[] moves = [.. legal.Where(move => move.Uci.StartsWith(coordinates, StringComparison.Ordinal))];
            if (moves.Length == 1)
            {
                await SubmitReviewBoardMoveAsync(moves[0]);
                return;
            }

            if (moves.Length > 1)
            {
                _practicePromotions = moves;
                ReviewPage.ReviewPracticeStatus.Text = Translate("ChoosePromotionPiece");
                RefreshReviewPractice();
                ReviewPage.ReviewPromotionChoices.Children[0].Focus();
                return;
            }
        }

        _practiceSource = _practiceSource != target && legal.Any(move => move.Uci.StartsWith(target, StringComparison.Ordinal))
            ? target : null;
        ReviewPage.ReviewPracticeStatus.Text = _practiceSource is null ? Translate("ChoosePieceThatCanMove") : Translate("ChooseDestination", target);
        PaintReviewBoard(_reviewMistakes[_reviewIndex]);
    }

    private async void ReviewPromote_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string piece })
            return;

        foreach (ChessMove move in _practicePromotions)
        {
            if (move.Uci[^1] == piece[0])
            {
                await SubmitReviewBoardMoveAsync(move);
                return;
            }
        }
    }

    private async Task SubmitReviewBoardMoveAsync(ChessMove move)
    {
        if (_refutation is { } refutation)
        {
            if (_refutationSearch is null && !refutation.IsOpponentTurn && refutation.TryPlay(move.Uci))
            {
                _practiceSource = null;
                _practicePromotions = [];
                await ContinueRefutationAsync(refutation);
            }

            return;
        }

        if (_mistakePractice is not { } practice || !practice.TrySubmit(move))
            return;

        _practiceSource = null;
        _practicePromotions = [];
        ReviewMistake mistake = _reviewMistakes[_reviewIndex];
        if (_betterMoveSession)
        {
            await AssessBetterMoveAttemptAsync(practice, mistake, move);
            return;
        }

        ReviewPage.ReviewPracticeStatus.Text = practice.MatchesRecommendation
            ? Translate("PracticeMatchedStockfish", practice.AttemptNotation!)
            : move.Uci == mistake.Played ? Translate("PracticeRepeatedMistake", practice.AttemptNotation!)
            : Translate("PracticeAnotherMove", practice.AttemptNotation!);
        RefreshReviewPractice();
        ReviewPage.ReviewRevealButton.Focus();
    }

    private void RefreshReviewPractice()
    {
        bool refuting = _refutation is not null;
        bool practicing = refuting || _mistakePractice is not null;
        ReviewPage.ReviewSearchOptions.IsVisible = !practicing && _reviewGame is not null && Model.HasReviewEngine;
        ReviewPage.ReviewBackButton.Content = _savedPracticeItem is not null ? Translate("BackToSavedPractice") : practicing ? Translate("BackToReview") : Translate("Back");
        ReviewPage.ReviewTimelinePanel.IsVisible = _finishedReview is not null && !practicing;
        RefreshSavePracticeButton();
        ReviewPage.ReviewReason.IsVisible = ReviewPage.ReviewPlayedMove.IsVisible = ReviewPage.ReviewCompareButtons.IsVisible = ReviewPage.ReviewMistakeNavigation.IsVisible = !practicing;
        ReviewPage.ReviewMistakeNavigation.IsVisible = !practicing && _reviewMistakes.Length > 1;
        ReviewPage.ReviewPracticeStatus.IsVisible = practicing;
        ReviewPage.ReviewPromotionChoices.IsVisible = _practicePromotions.Length > 0;
        ReviewPage.ReviewBetterButton.IsVisible = ReviewPage.ReviewBetterMove.IsVisible = _reviewRevealed && !practicing;
        ReviewPage.ReviewRevealButton.IsVisible = !refuting && !_reviewRevealed;
        ReviewPage.ReviewRevealButton.Content = Translate(_betterMoveSession ? "BetterMoveShowSolution" : "RevealStockfishMove");
        ReviewPage.ReviewPracticeButton.IsVisible = !refuting && !_betterMoveSession && (!practicing || _mistakePractice?.Attempt is not null);
        ReviewPage.ReviewPracticeButton.Content = practicing ? Translate("RetryMistake") : Translate("PracticeMistake");
        RefreshBetterMoveButtons();
        RefreshRefutationButtons();
        PaintReviewBoard(_reviewMistakes[_reviewIndex]);
    }
}
