using System.Diagnostics;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BlunderKind.Application;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private string? _homeDestination;
    private Button? _homeDestinationButton;
    private CancellationTokenSource? _loadingHomeProgress;
    private bool? _wideHome;

    private void SizeHome(double width)
    {
        bool wide = width >= 1040;
        double boardSize = wide
            ? Math.Clamp((Math.Min(width - 32, 1404) - 32) * 1.10 / 3.10 - 48, 230, 435)
            : Math.Clamp(width - 80, 180, 310);
        HomePage.HomeResumeGame.Width = boardSize;
        HomePage.HomeSavedBoard.Height = boardSize;

        if (_wideHome == wide)
            return;

        _wideHome = wide;
        HomePage.HomeLayout.ColumnDefinitions = [with(wide ? "1.10*,*,*" : "*")];
        HomePage.HomeLayout.RowDefinitions = [with(wide ? "Auto,Auto,Auto" : "Auto,Auto,Auto,Auto,Auto,Auto")];
        Grid.SetRowSpan(HomePage.HomeResumePanel, wide ? 3 : 1);
        Grid.SetColumn(HomePage.HomePlayPanel, wide ? 1 : 0);
        Grid.SetRow(HomePage.HomePlayPanel, wide ? 0 : 1);
        Grid.SetColumn(HomePage.HomeRecentPanel, wide ? 2 : 0);
        Grid.SetRow(HomePage.HomeRecentPanel, wide ? 0 : 2);
        Grid.SetColumn(HomePage.HomeLearnPanel, wide ? 1 : 0);
        Grid.SetRow(HomePage.HomeLearnPanel, wide ? 1 : 3);
        Grid.SetColumn(HomePage.HomeAnalyzePanel, wide ? 2 : 0);
        Grid.SetRow(HomePage.HomeAnalyzePanel, wide ? 1 : 4);
        Grid.SetColumn(HomePage.HomeProfilePanel, wide ? 1 : 0);
        Grid.SetColumnSpan(HomePage.HomeProfilePanel, wide ? 2 : 1);
        Grid.SetRow(HomePage.HomeProfilePanel, wide ? 2 : 5);
        HomePage.HomeProgressLayout.ColumnDefinitions = [with(wide ? "2*,3*" : "*")];
        Grid.SetColumn(HomePage.HomeProgressResults, wide ? 1 : 0);
        Grid.SetRow(HomePage.HomeProgressResults, wide ? 0 : 1);
        HomePage.HomeMistakeBoard.Width = HomePage.HomeMistakeBoard.Height = wide ? 117 : 104;
    }
    private void RefreshHome()
    {
        bool home = Model.IsHome && !Model.IsStarting && !Model.IsIntroductionOpen && !Model.IsSettingsOpen;
        bool showHome = home && !IsReviewOpen && !_studyOpen && _lessonSession is null;
        HomePage.IsVisible = showHome && _homeDestination is null;
        HomeDestinationPage.IsVisible = showHome && _homeDestination is not null;
        if (HomePage.IsVisible)
        {
            bool available = !Model.IsLoading && Model.Profile is not null;
            HomePage.HomeLayout.IsEnabled = available;
            HomePage.HomeProfileButton.IsEnabled = available;
            HomePage.HomeProfileName.Text = Model.Profile?.Name ?? Translate("Profile");
            Avalonia.Automation.AutomationProperties.SetName(HomePage.HomeProfileButton, HomePage.HomeProfileName.Text);
            HomePage.HomeTopAvatar.Source = HomeAvatar(Model.Profile);
            HomePage.HomeNotice.Text = Model.Notice;
            HomePage.HomeNotice.IsVisible = Model.Notice is not null;
        }

        RefreshHomeActivity();
    }

    private async void ReturnHome_Click(object? sender, RoutedEventArgs e)
    {
        _homeDestination = null;
        _homeDestinationButton = null;
        HomePage.Offset = default;
        await Model.OpenHomeAsync();
        FocusHomeAction();
    }

    private void HomeContinue_Click(object? sender, RoutedEventArgs e)
    {
        if (_homeActivity?.Saved is { } game)
            Model.ResumeHomeGame(game);

        Header.NewGameButton.Focus();
    }

    private void HomeIntroduction_Click(object? sender, RoutedEventArgs e) => Model.OpenIntroduction();

    private void HomeFirstGame_Click(object? sender, RoutedEventArgs e)
    {
        Model.OpenIntroduction();
        if (!Model.IsIntroductionOpen)
            return;

        _introductionStep = IntroductionStep.Opponent;
        RefreshIntroduction();
    }

    private void HomeAssessment_Click(object? sender, RoutedEventArgs e)
    {
        Model.OpenIntroduction();
        if (Model.IsIntroductionOpen)
            StartAssessment_Click(sender, e);
    }

    private async void HomeDestination_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string destination } button)
            return;

        _homeDestination = destination;
        _homeDestinationButton = button;
        HomeDestinationPage.HomeDestinationTitle.Text = Translate(destination);
        HomeDestinationPage.HomePlayActions.IsVisible = destination == "Play";
        HomeDestinationPage.HomeLearnActions.IsVisible = destination == "Learn";
        HomeDestinationPage.SavedPracticeLibrary.IsVisible = false;
        HomeDestinationPage.ReviewLibrary.IsVisible = destination == "Analyze";
        HomeDestinationPage.HomeProgressPanel.IsVisible = destination == "Progress";
        HomeDestinationPage.Offset = default;
        RefreshHome();
        HomeDestinationPage.CloseHomeDestinationButton.Content = Translate("BackToHome");
        HomeDestinationPage.CloseHomeDestinationButton.Focus();
        if (HomeDestinationPage.ReviewLibrary.IsVisible)
            await Task.WhenAll(LoadReviewLibraryAsync(), LoadStudyLibraryAsync());
        else if (HomeDestinationPage.HomeProgressPanel.IsVisible)
            await Task.WhenAll(LoadHomeProgressAsync(), LoadWeaknessesAsync());
    }

    private void CloseHomeDestination_Click(object? sender, RoutedEventArgs e) => CloseHomeDestination();

    private void CloseHomeDestination()
    {
        if (_homeDestination == "Saved practice")
        {
            _loadingSavedPractice?.Cancel();
            _homeDestination = "Learn";
            HomeDestinationPage.HomeDestinationTitle.Text = Translate("Learn");
            HomeDestinationPage.HomeLearnActions.IsVisible = true;
            HomeDestinationPage.SavedPracticeLibrary.IsVisible = false;
            HomeDestinationPage.CloseHomeDestinationButton.Content = Translate("BackToHome");
            HomeDestinationPage.Offset = default;
            HomeDestinationPage.SavedPracticeButton.Focus();
            return;
        }

        _loadingReviewLibrary?.Cancel();
        _loadingStudyLibrary?.Cancel();
        _importingLibraryPgn?.Cancel();
        CancelRepertoireTrainingLoad();
        CancelPersonalPuzzleLoad();
        _loadingHomeProgress?.Cancel();
        _loadingWeaknesses?.Cancel();
        _homeDestination = null;
        RefreshHome();
        if (_homeDestinationButton is { } button)
            button.Focus();
        else
            FocusHomeAction();

        _homeDestinationButton = null;
    }

    private void FocusHomeAction() => (HomePage.HomeContinueButton.IsVisible ? HomePage.HomeContinueButton : HomePage.HomeNewGameButton).Focus();

    private async Task LoadHomeProgressAsync()
    {
        if (Model.Profile is not { } profile)
            return;

        _loadingHomeProgress?.Cancel();
        using CancellationTokenSource loading = new();
        _loadingHomeProgress = loading;
        HomeDestinationPage.HomeProgressProfile.Text = profile.Name;
        HomeDestinationPage.HomeProgressSummary.Text = Translate("LoadingCompletedGames");
        HomeDestinationPage.HomeProgressHistory.Children.Clear();
        try
        {
            Task<IReadOnlyList<ChessGameSave>> gamesTask = Model.ReadCompletedGamesAsync(loading.Token);
            Task<IReadOnlyDictionary<Guid, LocalRatingChange>> ratingsTask = Model.ReadLocalRatingChangesAsync(profile.Id, loading.Token);
            await Task.WhenAll(gamesTask, ratingsTask);
            IReadOnlyList<ChessGameSave> games = await gamesTask;
            IReadOnlyDictionary<Guid, LocalRatingChange> ratings = await ratingsTask;
            if (!loading.IsCancellationRequested && Model.Profile?.Id == profile.Id)
            {
                HomeDestinationPage.HomeProgressSummary.Text = CompletedGameSummary(games.Count);
                foreach (ChessGameSave game in games.Take(12))
                {
                    StackPanel row = new() { Spacing = 3 };
                    row.Children.Add(new TextBlock
                    {
                        Text = DescribeReviewGame(game),
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    });
                    if (ratings.TryGetValue(game.Id, out LocalRatingChange? change))
                    {
                        TextBlock rating = new() { Text = DescribeRatingChange(change), Foreground = Avalonia.Media.Brushes.Wheat,
                            TextWrapping = Avalonia.Media.TextWrapping.Wrap };
                        AutomationProperties.SetAutomationId(rating, $"history-rating-change-{game.Id:N}");
                        row.Children.Add(rating);
                    }
                    else if (game.Settings.Rules == PlayRules.Rated && game.Moves.Length < 2)
                    {
                        row.Children.Add(new TextBlock { Text = Translate("RatingEndedEarly"), TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                    }

                    HomeDestinationPage.HomeProgressHistory.Children.Add(row);
                }
            }
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (!loading.IsCancellationRequested)
                HomeDestinationPage.HomeProgressSummary.Text = Translate("CompletedGamesCouldNotBeCounted");
        }
        finally
        {
            if (_loadingHomeProgress == loading)
                _loadingHomeProgress = null;
        }
    }
}
