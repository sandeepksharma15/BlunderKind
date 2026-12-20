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
    private CancellationTokenSource? _loadingPersonalPuzzles;
    private Button? _loadingPersonalPuzzleButton;
    private PersonalPuzzleReview[]? _personalPuzzleSession;
    private Guid _personalPuzzleProfile;
    private int _lastPersonalPuzzle = -1;

    private async void PersonalPuzzles_Click(object? sender, RoutedEventArgs e)
        => await OpenPersonalPuzzlesAsync(HomeDestinationPage.PersonalPuzzlesButton,
            HomeDestinationPage.PersonalPuzzleStatus, "Learn");

    private async Task OpenPersonalPuzzlesAsync(Button button, TextBlock status, string destination, ReviewWeaknessKey? filter = null)
    {
        if (_loadingPersonalPuzzles is not null || Model.Profile is not { } profile)
            return;

        using CancellationTokenSource loading = new();
        _loadingPersonalPuzzles = loading;
        _loadingPersonalPuzzleButton = button;
        button.IsEnabled = false;
        ShowPersonalPuzzleStatus(status, Translate("PersonalPuzzlesLoading"));
        try
        {
            IReadOnlyList<PersonalPuzzleReview> all = await Model.ReadPersonalPuzzlesAsync(profile.Id, loading.Token);
            if (loading.IsCancellationRequested || Model.Profile?.Id != profile.Id
                || _homeDestination != destination || _lessonSession is not null)
                return;

            if (filter is { } key)
                all = [.. all.Where(item => key.Matches(item.Puzzle))];

            if (all.Count == 0 && filter is { } weakness && CuratedWeaknessLessons(weakness) is { Count: > 0 } curated)
            {
                ShowPersonalPuzzleStatus(status, null);
                OpenLessonTrack(WeaknessTitle(weakness), curated, button);
                return;
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            PersonalPuzzleReview[] due = [.. all.TakeWhile(item => item.Schedule.DueAt <= now)];
            if (due.Length == 0)
            {
                ShowPersonalPuzzleStatus(status, all.Count == 0
                    ? Translate(filter is null ? "PersonalPuzzlesEmpty" : "ReviewWeaknessNoPuzzles")
                    : Translate("PersonalPuzzleNextReview", all[0].Schedule.DueAt.ToLocalTime()));
                return;
            }

            _personalPuzzleProfile = profile.Id;
            _personalPuzzleSession = due;
            _lastPersonalPuzzle = -1;
            ShowPersonalPuzzleStatus(status, null);
            ChessLesson lesson = new(Translate("PersonalPuzzles"), Translate("PersonalPuzzleFindMove"),
                [.. due.Select(item => new LessonPuzzle(Translate("PersonalPuzzleFindMove"),
                    Translate("PersonalPuzzleLineFinished"), item.Puzzle.Position.Fen, item.Puzzle.Solution, EndsInMate: false))]);
            OpenLessonTrack(Translate("PersonalPuzzles"), [lesson], button);
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (!loading.IsCancellationRequested && Model.Profile?.Id == profile.Id)
                ShowPersonalPuzzleStatus(status, Translate("PersonalPuzzlesLoadFailed"));
        }
        finally
        {
            if (_loadingPersonalPuzzles == loading)
            {
                _loadingPersonalPuzzles = null;
                _loadingPersonalPuzzleButton = null;
                button.IsEnabled = true;
            }
        }
    }

    private static IReadOnlyList<ChessLesson> CuratedWeaknessLessons(ReviewWeaknessKey key) => (key.Phase, key.Motif) switch
    {
        (ReviewGamePhase.Endgame, _) => PawnEndgameLessons.All,
        (_, ReviewMotif.HangingPiece) => [.. TacticalChessDrills.ForPiece().Where(lesson => lesson.Title == "Move to safety")],
        (_, ReviewMotif.MissedMate) => [.. TacticalChessDrills.ForPiece().Where(lesson => lesson.Title == "Mate in one")],
        _ => []
    };

    private void CancelPersonalPuzzleLoad()
    {
        _loadingPersonalPuzzles?.Cancel();
        _loadingPersonalPuzzles = null;
        if (_loadingPersonalPuzzleButton is { } button)
            button.IsEnabled = true;
        _loadingPersonalPuzzleButton = null;
        ShowPersonalPuzzleStatus(HomeDestinationPage.PersonalPuzzleStatus, null);
    }

    private static void ShowPersonalPuzzleStatus(TextBlock status, string? message)
    {
        status.Text = message;
        status.IsVisible = message is not null;
        if (message is not null)
            Dispatcher.UIThread.Post(() => status.BringIntoView(), DispatcherPriority.Background);
    }

    private async Task GradePersonalPuzzleAsync(ChessLessonSession session, bool recalled)
    {
        if (_personalPuzzleSession is not { } cards || _lastPersonalPuzzle == session.Index || (recalled && !session.Answered))
            return;

        int index = session.Index;
        _lastPersonalPuzzle = index;
        PersonalPuzzleReview previous = cards[index];
        SpacedReviewSchedule schedule = SpacedReviewScheduler.Schedule(previous.Schedule, recalled, DateTimeOffset.UtcNow);
        string status;
        try
        {
            bool saved = await Model.SavePersonalPuzzleAsync(_personalPuzzleProfile, previous, schedule);
            status = saved ? Translate("PersonalPuzzleNextReview", schedule.DueAt.ToLocalTime())
                : Translate("PersonalPuzzleAlreadyScheduled");
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            status = Translate("PersonalPuzzleSaveFailed");
        }

        if (_lessonSession == session && session.Index == index)
            LessonPage.RepertoireReviewStatus.Text = status;
    }
}
