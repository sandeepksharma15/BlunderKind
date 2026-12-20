using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using BlunderKind.Application;
using BlunderKind.Training;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private sealed record DueRepertoireCard(RepertoireCard Card, RepertoireReview? Previous);

    private CancellationTokenSource? _loadingRepertoireTraining;
    private IReadOnlyList<DueRepertoireCard>? _repertoireSession;
    private Guid _repertoireProfile;
    private int _lastReviewedCard = -1;

    private async void RepertoireTraining_Click(object? sender, RoutedEventArgs e)
    {
        if (_loadingRepertoireTraining is not null || Model.Profile is not { } profile)
            return;

        using CancellationTokenSource loading = new();
        _loadingRepertoireTraining = loading;
        HomeDestinationPage.RepertoireTrainingButton.IsEnabled = false;
        ShowRepertoireTrainingStatus(Translate("LoadingRepertoire"));
        try
        {
            (IReadOnlyList<RepertoireCard> cards, IReadOnlyList<RepertoireReview> reviews) =
                await Model.ReadRepertoireTrainingAsync(profile.Id, loading.Token);
            if (loading.IsCancellationRequested || Model.Profile?.Id != profile.Id
                || _homeDestination != "Learn" || _lessonSession is not null)
            {
                return;
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            Dictionary<string, RepertoireReview> schedules = reviews.ToDictionary(review => review.CardKey, StringComparer.Ordinal);
            DueRepertoireCard[] queued = [.. cards.Select(card => new DueRepertoireCard(card, schedules.GetValueOrDefault(card.Key)))
                .OrderBy(item => item.Previous?.DueAt ?? now)];
            DueRepertoireCard[] due = [.. queued.TakeWhile(item => item.Previous is null || item.Previous.DueAt <= now)];
            if (due.Length == 0)
            {
                ShowRepertoireTrainingStatus(queued.Length == 0
                    ? Translate("RepertoirePracticeEmpty")
                    : Translate("NextRepertoireReview", queued[0].Previous!.DueAt.ToLocalTime()));
                return;
            }

            _repertoireProfile = profile.Id;
            _repertoireSession = due;
            _lastReviewedCard = -1;
            ShowRepertoireTrainingStatus(null);
            ChessLesson lesson = new(Translate("RepertoirePractice"), Translate("RecallSavedMoves"),
                [.. due.Select(item => item.Card.Exercise)]);
            OpenLessonTrack(Translate("RepertoirePractice"), [lesson], HomeDestinationPage.RepertoireTrainingButton);
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (!loading.IsCancellationRequested && Model.Profile?.Id == profile.Id)
                ShowRepertoireTrainingStatus(Translate("RepertoirePracticeLoadFailed"));
        }
        finally
        {
            if (_loadingRepertoireTraining == loading)
            {
                _loadingRepertoireTraining = null;
                HomeDestinationPage.RepertoireTrainingButton.IsEnabled = true;
            }
        }
    }

    private void CancelRepertoireTrainingLoad()
    {
        _loadingRepertoireTraining?.Cancel();
        _loadingRepertoireTraining = null;
        HomeDestinationPage.RepertoireTrainingButton.IsEnabled = true;
        ShowRepertoireTrainingStatus(null);
    }

    private void ShowRepertoireTrainingStatus(string? message)
    {
        HomeDestinationPage.RepertoireTrainingStatus.Text = message;
        HomeDestinationPage.RepertoireTrainingStatus.IsVisible = message is not null;
        if (message is not null)
            Dispatcher.UIThread.Post(() => HomeDestinationPage.RepertoireTrainingStatus.BringIntoView(), DispatcherPriority.Background);
    }

    private async Task PlayRepertoireReplyAsync(ChessLessonSession session, int index)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(450));
        if (_lessonSession != session || session.Index != index
            || session.Exercise is not RepertoireExercise { OpponentReply: { } reply })
            return;

        session.PlayRepertoireReply();
        RefreshLessonPrompt(session);
        LessonPage.LessonFeedback.Text = Translate("RepertoireOpponentPlayed", reply.Notation);
        PaintLessonBoard(session);
        RefreshLessonActions(session);
    }

    private static string RepertoireAccuracy(RepertoireReview review)
        => Translate("RepertoireFirstTryAccuracy", review.CorrectAttempts, review.Attempts);

    private async Task GradeRepertoireCardAsync(ChessLessonSession session, bool recalled)
    {
        if (_repertoireSession is not { } cards || _lastReviewedCard == session.Index)
            return;

        int index = session.Index;
        _lastReviewedCard = index;
        DueRepertoireCard item = cards[index];
        RepertoireReview review = RepertoireTraining.Schedule(item.Card.Key, item.Previous, recalled, DateTimeOffset.UtcNow);
        string status;
        try
        {
            bool saved = await Model.SaveRepertoireReviewAsync(_repertoireProfile, review, item.Previous);
            status = saved ? $"{RepertoireAccuracy(review)}\n{Translate("NextRepertoireReview", review.DueAt.ToLocalTime())}"
                : Translate("RepertoireReviewAlreadyScheduled");
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            status = Translate("RepertoireReviewSaveFailed");
        }

        if (_lessonSession == session && session.Index == index)
            LessonPage.RepertoireReviewStatus.Text = status;
    }
}
