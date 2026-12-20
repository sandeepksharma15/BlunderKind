using System.Diagnostics;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using BlunderKind.Application;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private CancellationTokenSource? _loadingSavedPractice;
    private SavedPractice? _savedPracticeItem;
    private readonly HashSet<int> _savedPracticePlies = [];
    private bool _changingSavedPractice;
    private int _readingSavedPracticeRun = -1;

    private async void SavedPractice_Click(object? sender, RoutedEventArgs e)
    {
        CancelRepertoireTrainingLoad();
        CancelPersonalPuzzleLoad();
        _homeDestination = "Saved practice";
        HomeDestinationPage.HomeDestinationTitle.Text = Translate("SavedPractice");
        HomeDestinationPage.HomeLearnActions.IsVisible = false;
        HomeDestinationPage.SavedPracticeLibrary.IsVisible = true;
        HomeDestinationPage.CloseHomeDestinationButton.Content = Translate("BackToLearn");
        HomeDestinationPage.Offset = default;
        HomeDestinationPage.CloseHomeDestinationButton.Focus();
        await LoadSavedPracticeAsync();
    }

    private async Task LoadSavedPracticeAsync()
    {
        _loadingSavedPractice?.Cancel();
        using CancellationTokenSource loading = new();
        _loadingSavedPractice = loading;
        HomeDestinationPage.SavedPracticeEntries.Children.Clear();
        HomeDestinationPage.SavedPracticeStatus.Text = Translate("LoadingSavedPositions");
        try
        {
            IReadOnlyList<SavedPractice> entries = await Model.ReadSavedPracticeAsync(cancellationToken: loading.Token);
            if (loading.IsCancellationRequested)
                return;

            HomeDestinationPage.SavedPracticeStatus.Text = entries.Count == 0 ? Translate("SavedPracticeEmpty") : null;
            foreach (SavedPractice item in entries)
            {
                ReviewMistake mistake = item.Mistake;
                string turn = Translate("ToMove", SideName(mistake.Before.SideToMove));
                string heading = Translate("ReviewMoveAndSide", mistake.Before.FullmoveNumber, turn);
                Button practice = new()
                {
                    Content = new TextBlock
                    {
                        Text = $"{heading}\n{LessonText.Translate(mistake.Reason)} · {item.SavedAt.LocalDateTime:g}",
                        TextWrapping = TextWrapping.Wrap
                    }
                };
                practice.Classes.Add("home-action");
                AutomationProperties.SetAutomationId(practice, $"saved-practice-item-{item.GameId:N}-{mistake.Ply}");
                practice.Click += (_, _) => OpenSavedPractice(item);
                HomeDestinationPage.SavedPracticeEntries.Children.Add(practice);
            }
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (!loading.IsCancellationRequested)
                HomeDestinationPage.SavedPracticeStatus.Text = Translate("SavedPracticeLoadFailed");
        }
        finally
        {
            if (_loadingSavedPractice == loading)
                _loadingSavedPractice = null;
        }
    }

    private void OpenSavedPractice(SavedPractice item)
    {
        _reviewRun++;
        _savedPracticeItem = item;
        _reviewGame = null;
        _finishedReview = null;
        _reviewMistakes = [item.Mistake];
        _savedPracticePlies.Clear();
        _savedPracticePlies.Add(item.Mistake.Ply);
        ReviewPage.ReviewPageTitle.Text = Translate("SavedPractice");
        ReviewPage.ReviewGameDetail.Text = LessonText.Translate(item.Mistake.Reason);
        ReviewPage.ReviewStatus.Text = null;
        ReviewPage.ReviewProgress.IsVisible = ReviewPage.ReviewSearchOptions.IsVisible = false;
        ReviewPage.ReviewLayout.IsVisible = true;
        ReviewPage.Offset = default;
        ShowMistake(0);
        Refresh();
        StartReviewPractice();
    }

    private async Task LoadSavedPracticeMarkersAsync(Guid gameId, int run)
    {
        _readingSavedPracticeRun = run;
        RefreshSavePracticeButton();
        try
        {
            IReadOnlyList<SavedPractice> saved = await Model.ReadSavedPracticeAsync(gameId);
            if (_reviewRun == run)
                _savedPracticePlies.UnionWith(saved.Select(item => item.Mistake.Ply));
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
        }
        finally
        {
            if (_readingSavedPracticeRun == run)
            {
                _readingSavedPracticeRun = -1;
                if (_reviewRun == run)
                    RefreshSavePracticeButton();
            }
        }
    }

    private void RefreshSavePracticeButton()
    {
        ReviewPage.SavePracticeButton.IsVisible = IsReviewOpen && _reviewIndex >= 0 && _mistakePractice is null && _refutation is null;
        ReviewPage.SavePracticeStatus.IsVisible = false;
        if (!ReviewPage.SavePracticeButton.IsVisible)
            return;

        bool saved = _savedPracticePlies.Contains(_reviewMistakes[_reviewIndex].Ply);
        ReviewPage.SavePracticeButton.Content = saved ? Translate("RemoveFromSavedPractice") : Translate("SaveForLater");
        ReviewPage.SavePracticeButton.IsEnabled = !_changingSavedPractice && _readingSavedPracticeRun != _reviewRun;
    }

    private async void SavePractice_Click(object? sender, RoutedEventArgs e)
    {
        Guid? gameId = _reviewGame?.Id ?? _savedPracticeItem?.GameId;
        if (_changingSavedPractice || _readingSavedPracticeRun == _reviewRun || gameId is not { } id || _reviewIndex < 0)
            return;

        int run = _reviewRun;
        ReviewMistake mistake = _reviewMistakes[_reviewIndex];
        bool save = !_savedPracticePlies.Contains(mistake.Ply);
        _changingSavedPractice = true;
        ReviewPage.SavePracticeButton.IsEnabled = false;
        ReviewPage.SavePracticeStatus.Text = null;
        ReviewPage.SavePracticeStatus.IsVisible = false;
        try
        {
            await Model.SetSavedPracticeAsync(new(id, DateTimeOffset.UtcNow, mistake), save);
            if (_reviewRun == run)
            {
                if (save)
                    _savedPracticePlies.Add(mistake.Ply);
                else
                    _savedPracticePlies.Remove(mistake.Ply);
            }
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (_reviewRun == run)
                ReviewPage.SavePracticeStatus.Text = Translate("SavedPracticeUpdateFailed");
        }
        finally
        {
            _changingSavedPractice = false;
            if (IsReviewOpen)
            {
                RefreshSavePracticeButton();
                ReviewPage.SavePracticeStatus.IsVisible = _reviewRun == run && ReviewPage.SavePracticeStatus.Text is not null;
            }
        }
    }
}
