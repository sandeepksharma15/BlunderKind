using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using BlunderKind.Application;
using BlunderKind.Domain;
using BlunderKind.Training;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private HomeActivity? _homeActivity;
    private Guid? _homeActivityProfile;
    private CancellationTokenSource? _loadingHomeActivity;
    private HomeBoard? _homeSavedPreview;
    private HomeBoard? _homeMistakePreview;

    private void RefreshHomeActivity()
    {
        if (!HomePage.IsVisible)
        {
            _loadingHomeActivity?.Cancel();
            _homeActivityProfile = null;
            return;
        }

        if (Model.Profile is not { } profile || Model.IsLoading)
            return;

        if (_homeActivityProfile != profile.Id || _homeActivity is null && _loadingHomeActivity is null)
        {
            _homeActivityProfile = profile.Id;
            _homeActivity = null;
            PaintHomeActivity();
            _ = LoadHomeActivityAsync(profile.Id);
        }
        else
        {
            PaintHomeActivity();
        }
    }

    private async Task LoadHomeActivityAsync(Guid profileId)
    {
        _loadingHomeActivity?.Cancel();
        using CancellationTokenSource loading = new();
        _loadingHomeActivity = loading;
        try
        {
            HomeActivity activity = await Model.ReadHomeActivityAsync(profileId, loading.Token);
            if (!loading.IsCancellationRequested && Model.Profile?.Id == profileId && HomePage.IsVisible)
            {
                _homeActivity = activity;
                LoadHomeLessonProgress(profileId, activity.Lessons);
                PaintHomeActivity();
            }
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (!loading.IsCancellationRequested && HomePage.IsVisible && Model.Profile?.Id == profileId)
            {
                HomePage.HomeNotice.Text = Translate("HomeActivityUnavailable");
                HomePage.HomeNotice.IsVisible = true;
                HomePage.HomeContinueDetail.Text = Translate("HomeActivityUnavailable");
            }
        }
        finally
        {
            if (_loadingHomeActivity == loading)
                _loadingHomeActivity = null;
        }
    }

    private void PaintHomeActivity()
    {
        if (Model.Profile is not { } profile)
            return;

        HomeActivity? activity = _homeActivity;

        GameSettings? quick = activity?.QuickPlay;
        bool available = !Model.IsLoading;
        PaintHomeResume(activity, profile, available);
        PaintRecentHomeGames(activity?.RecentSaved, profile);
        HomePage.HomeQuickDetail.Text = quick is null ? Translate("HomeNoQuickPlay") : Translate("HomeQuickCaption", DescribeTimeControl(quick));
        HomePage.HomeQuickPlayButton.Content = quick is null ? null : Translate("HomePlayNamedOpponent", OpponentName(quick));
        HomePage.HomeQuickPlayButton.IsVisible = quick is not null;
        HomePage.HomeQuickPlayButton.IsEnabled = quick is not null && available && Model.CanStartHomeQuickPlay(quick);
        if (quick is not null && !HomePage.HomeQuickPlayButton.IsEnabled && available)
            HomePage.HomeQuickDetail.Text = Translate("HomeQuickEngineMissing", HomePage.HomeQuickDetail.Text!);

        HomePage.HomePlayerName.Text = profile.Name;
        HomePage.HomeProfilePortrait.Source = HomeAvatar(profile);
        HomePage.HomeCompletedCount.Text = activity is null ? Translate("HomeLoadingActivity") : CompletedGameSummary(activity.Completed);
        HomePage.HomeWins.Text = activity?.Wins.ToString() ?? "–";
        HomePage.HomeDraws.Text = activity?.Draws.ToString() ?? "–";
        HomePage.HomeLosses.Text = activity?.Losses.ToString() ?? "–";
        PaintHomeRating(activity?.RatingSummary);

        PaintHomeLesson();
        ReviewMistake? mistake = activity?.Mistake;
        bool reviewable = activity?.LastCompleted is { Moves.Length: > 0 };
        HomePage.HomeMistakeDetail.Text = mistake is not null
            ? Translate("HomeLastMistake", mistake.PlayedNotation)
            : Translate(reviewable && activity!.ReviewCached ? "HomeNoReviewMistake"
                : reviewable ? "HomeReviewToFindMistake" : "HomeNoReviewGame");
        HomePage.HomeMistakeButton.IsVisible = mistake is not null || reviewable && !activity!.ReviewCached;
        HomePage.HomeMistakeButton.Content = Translate(mistake is not null ? "HomeRetryPosition" : "HomeReviewLastGame");
        if (mistake is not null)
            PaintHomeBoard(HomePage.HomeMistakeBoard, ref _homeMistakePreview, mistake.Before,
                mistake.Before.SideToMove == ChessColor.Black, mistake.Played, true);
        else
            HomePage.HomeMistakeBoard.IsVisible = false;
    }

    private void PaintHomeRating(LocalRatingSummary? summary)
    {
        HomePage.HomeBlitzRating.Text = DescribeHomeRating(summary?.ForPool(LocalRatingPool.Blitz));
        HomePage.HomeRapidRating.Text = DescribeHomeRating(summary?.ForPool(LocalRatingPool.Rapid));
        HomePage.HomeClassicalRating.Text = DescribeHomeRating(summary?.ForPool(LocalRatingPool.Classical));
        (StockfishOpponent Opponent, LocalRatingPool Pool)? recommended = RecommendHomeOpponent(summary);
        HomePage.HomeRecommendedOpponent.IsVisible = recommended is not null;
        if (recommended is not { } choice)
            return;

        HomePage.HomeRecommendedPortrait.Source = OpponentPortrait(choice.Opponent);
        HomePage.HomeRecommendedName.Text = choice.Opponent.Name;
        HomePage.HomeRecommendedDetail.Text = Translate("HomeRecommendedPoolElo", Translate($"RatingPool{choice.Pool}"), choice.Opponent.EstimatedElo);
        HomePage.HomeRecommendedButton.IsEnabled = Model.FindEngine(ComputerEngine.StockfishId)?.FindCandidates is not null;
    }

    private static string DescribeHomeRating(LocalEloRating? rating) => rating is null ? Translate("HomeUnrated")
        : rating.IsProvisional ? Translate("HomeProvisionalRating", rating.DisplayElo) : rating.DisplayElo.ToString();

    private static (StockfishOpponent Opponent, LocalRatingPool Pool)? RecommendHomeOpponent(LocalRatingSummary? summary)
        => summary?.LastPool is { } pool && summary.ForPool(pool) is { } rating && LocalRating.RecommendOpponent(rating) is { } opponent
            ? (opponent, pool) : null;

    private void HomeRecommendedOpponent_Click(object? sender, RoutedEventArgs e)
    {
        if (!Model.IsHome || Model.IsLoading || Model.Profile?.Id != _homeActivityProfile
            || Model.FindEngine(ComputerEngine.StockfishId)?.FindCandidates is null || RecommendHomeOpponent(_homeActivity?.RatingSummary) is not { } choice)
            return;

        _recommendedStart = choice;
        Model.RequestNewGame();
    }

    private string OpponentName(GameSettings settings) => settings.EngineMatch is not null || !settings.ComputerOpponent
        ? Model.DescribeGameMode(settings)
        : settings.ResolveOpponent()?.Name
            ?? (settings.StockfishElo is { } elo ? $"Stockfish · {elo.TargetElo} Elo" : Model.DescribeComputerEngine(settings));

    private static string CompletedGameSummary(int count) => count switch
    {
        0 => Translate("NoCompletedGamesYet"),
        1 => Translate("OneCompletedGame"),
        _ => Translate("CompletedGameCount", count)
    };

    private sealed class HomeBoard
    {
        public UniformGrid Tiles { get; } = new() { Rows = 8, Columns = 8 };
        public BoardArrows Arrows { get; } = new() { IsHitTestVisible = false, ClipToBounds = true };
    }

    private void PaintHomeBoard(Border frame, ref HomeBoard? preview, ChessPosition position, bool flipped, string? move, bool mistake)
    {
        if (_boardTheme is not { } theme)
            return;

        if (preview is null)
        {
            preview = new HomeBoard();
            Grid board = new() { IsHitTestVisible = false };
            board.Children.Add(preview.Tiles);
            board.Children.Add(preview.Arrows);
            frame.Child = board;
        }

        PaintMiniBoard(preview.Tiles, position.ReadPieces(), theme, _pieceTheme, flipped);

        if (mistake && move is { Length: >= 4 })
            preview.Arrows.SetStudyMarks([new(StudyMarkColor.Red, move[..2], move[2..4])], flipped);
        else
            preview.Arrows.SetMoves(flipped, move, null, null);

        AutomationProperties.SetName(frame, Translate(mistake ? "HomeMistakeBoardLabel" : "HomeSavedBoardLabel",
            Translate("ToMove", SideName(position.SideToMove))));
        frame.IsVisible = true;
    }

    private void PaintMiniBoard(UniformGrid tiles, char[] pieces, BoardTheme board, PieceTheme? theme, bool flipped = false)
    {
        if (tiles.Children.Count == 0)
        {
            for (int index = 0; index < 64; index++)
                tiles.Children.Add(new Border { Child = new Image { Stretch = Stretch.Uniform } });
        }

        IBrush light = TileBrush(board.Light);
        IBrush dark = TileBrush(board.Dark);
        for (int index = 0; index < pieces.Length; index++)
        {
            Border tile = (Border)tiles.Children[index];
            tile.Background = (index / 8 + index % 8) % 2 == 0 ? light : dark;
            char piece = pieces[flipped ? 63 - index : index];
            ((Image)tile.Child!).Source = theme is not null && piece != '\0' ? PieceImage(theme, piece) : null;
        }
    }

    private void HomeQuickPlay_Click(object? sender, RoutedEventArgs e)
    {
        if (_homeActivity?.QuickPlay is { } settings && !Model.IsLoading && Model.IsHome && Model.Profile is not null
            && Model.CanStartHomeQuickPlay(settings))
        {
            Model.StartNewGame(settings);
            Header.NewGameButton.Focus();
        }
    }

    private async void HomeMistake_Click(object? sender, RoutedEventArgs e)
    {
        if (_homeActivity?.LastCompleted is { Moves.Length: > 0 } game)
            await OpenReviewAsync(game, _homeActivity.Mistake?.Ply);
    }
}
