using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using BlunderKind.Application;
using BlunderKind.Domain;
using BlunderKind.Training;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    #region Fields

    private enum ReviewPosition
    {
        Before,
        Played,
        Better
    }

    private sealed record ReviewSquare(string Name, bool Light, Button Button, Border Highlight, Image Piece);

    private readonly List<ReviewSquare> _reviewSquares = [];
    private CancellationTokenSource? _loadingReviewLibrary;
    private ChessGameSave? _reviewGame;
    private ReviewMistake[] _reviewMistakes = [];
    private int _reviewIndex = -1;
    private int _reviewRun;
    private ReviewPosition _reviewPosition;

    private bool IsReviewOpen => _reviewGame is not null || _savedPracticeItem is not null;

    #endregion

    #region Methods

    private void SizeReview(double width)
    {
        bool wide = width >= 760;
        bool compareNotes = ReviewPage.ReviewNotesPanel.IsVisible && width >= 1000;
        ReviewPage.ReviewLayout.ColumnDefinitions = [with(compareNotes ? "1.2*,1*,0.9*" : wide ? "*,*" : "*")];
        ReviewPage.ReviewLayout.RowDefinitions = [with(compareNotes ? "Auto" : wide ? "Auto,Auto" : "Auto,Auto,Auto")];
        Grid.SetColumn(ReviewPage.ReviewDetail, wide ? 1 : 0);
        Grid.SetRow(ReviewPage.ReviewDetail, wide ? 0 : 1);
        Grid.SetColumn(ReviewPage.ReviewNotesPanel, compareNotes ? 2 : wide ? 1 : 0);
        Grid.SetRow(ReviewPage.ReviewNotesPanel, compareNotes ? 0 : wide ? 1 : 2);
        double size = compareNotes ? (Math.Min(width - 36, 1030) - 28) * 1.2 / 3.1
            : Math.Clamp(wide ? (width - 56) / 2 : width - 38, 0, 460);
        ReviewPage.ReviewBoardFrame.Width = ReviewPage.ReviewBoardFrame.Height = size;
    }

    private async Task LoadReviewLibraryAsync()
    {
        _loadingReviewLibrary?.Cancel();
        using CancellationTokenSource loading = new();
        _loadingReviewLibrary = loading;
        GameLibraryFilter? filter = _gameLibraryFilter;
        Guid? profileId = Model.Profile?.Id;
        HomeDestinationPage.ReviewLibraryStatus.Text = Translate("LoadingCompletedGames");
        HomeDestinationPage.ReviewLibraryGames.Children.Clear();
        try
        {
            IReadOnlyList<ChessGameSave> games = await Model.ReadCompletedGamesAsync(loading.Token);
            IReadOnlySet<Guid> reviewed = profileId is Guid owner
                ? await Model.ReadReviewedGameIdsAsync(owner, loading.Token) : new HashSet<Guid>();
            if (loading.IsCancellationRequested || Model.Profile?.Id != profileId)
                return;

            HomeDestinationPage.ReviewLibraryStatus.Text = games.Count == 0 ? Translate("CompletedGamesHere") : null;
            foreach (ChessGameSave game in games.Where(game => game.Moves.Length > 0))
            {
                string description = DescribeReviewGame(game);
                bool hasReview = reviewed.Contains(game.Id);
                if (filter is not null)
                {
                    string searchText = string.Join(' ', description, OpeningPosition.Find(game.Settings.OpeningId)?.Name);
                    if (!filter.Matches(GameLibraryMetadata.FromGame(game, searchText, hasReview)))
                        continue;
                }

                Button review = new()
                {
                    Content = new TextBlock
                    {
                        Text = $"{description} · {Translate(hasReview ? "LibraryReviewed" : "LibraryUnreviewed")}",
                        TextWrapping = TextWrapping.Wrap
                    }
                };
                review.Classes.Add("home-action");
                AutomationProperties.SetAutomationId(review, $"review-game-{game.Id:N}");
                review.Click += async (_, _) => await OpenReviewAsync(game,
                    findBetterMoves: HomeDestinationPage.OpenReviewInPractice.IsChecked == true,
                    reflectFirst: HomeDestinationPage.OpenReviewWithReflection.IsChecked == true);
                HomeDestinationPage.ReviewLibraryGames.Children.Add(review);
            }

            if (games.Count > 0 && HomeDestinationPage.ReviewLibraryGames.Children.Count == 0)
                HomeDestinationPage.ReviewLibraryStatus.Text = Translate(filter is null ? "NoCompletedGamesWithMoves" : "LibraryNoGamesMatch");
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (!loading.IsCancellationRequested)
                HomeDestinationPage.ReviewLibraryStatus.Text = Translate("CompletedGamesLoadFailed");
        }
        finally
        {
            if (_loadingReviewLibrary == loading)
                _loadingReviewLibrary = null;
        }
    }

    private string DescribeReviewGame(ChessGameSave game)
        => $"{Model.DescribeGameMode(game.Settings)} · {PlayBoardViewModel.DescribeOutcome(game.Outcome)}\n{game.UpdatedAt.LocalDateTime:g}";

    private async void ReviewCompleted_Click(object? sender, RoutedEventArgs e)
    {
        if (Model.CurrentCompletedGame is { } game)
            await OpenReviewAsync(game, reflectFirst: true);
    }

    private async Task OpenReviewAsync(ChessGameSave game, int? practicePly = null, bool findBetterMoves = false, bool reflectFirst = false)
    {
        _reviewGame = game;
        _savedPracticeItem = null;
        ResetReviewReflection();
        ReviewPage.ReflectionActions.IsVisible = true;
        ReviewPage.ReflectFirstCheckBox.IsChecked = reflectFirst;
        ReviewPage.ReviewNoteEditor.MaxLength = GameReview.MaximumNoteLength;
        ReviewPage.ReviewPageTitle.Text = Translate("GameReview");
        ReviewPage.ReviewGameDetail.Text = DescribeReviewGame(game);
        ReviewPage.ReviewDepthChoice.Minimum = GameReview.MinimumDepth;
        ReviewPage.ReviewDepthChoice.Maximum = GameReview.MaximumDepth;
        ReviewPage.ReviewDepthChoice.Value ??= GameReview.DefaultDepth;
        ReviewPage.Offset = default;
        Refresh();
        ReviewPage.ReviewBackButton.Focus();
        Task notes = LoadReviewNotesAsync(game);
        if (reflectFirst)
            ShowReflection(game);
        else
            await RunReviewAsync(game, practicePly, findBetterMoves);

        await notes;
    }

    private async void RetryReview_Click(object? sender, RoutedEventArgs e)
    {
        if (_reviewGame is not { } game)
            return;

        int? selectedPly = _selectedTimelineMove?.Tag as int?;
        int run = _reviewRun;
        ReviewPage.ReviewRetryButton.IsEnabled = false;
        await SaveCurrentReviewNoteAsync();
        if (_reviewRun != run || _reviewGame?.Id != game.Id)
            return;

        ReviewPage.ReflectFirstCheckBox.IsChecked = false;
        await RunReviewAsync(game, selectedPly: selectedPly);
    }

    private async Task RunReviewAsync(ChessGameSave game, int? practicePly = null, bool findBetterMoves = false, int? selectedPly = null)
    {
        int run = ++_reviewRun;
        _reviewMistakes = [];
        _reviewIndex = -1;
        _finishedReview = null;
        _savedPracticePlies.Clear();
        ResetReviewPractice();
        ReviewPage.ReviewLayout.IsVisible = ReviewPage.ReviewSearchOptions.IsVisible = ReviewPage.ReviewProgress.IsVisible = false;
        ReviewPage.FindBetterMovesButton.IsVisible = false;
        ReviewPage.ReviewNotesPanel.IsVisible = false;
        ReviewPage.ReviewStatus.Text = Translate("OpeningReview");
        ReviewPage.ReviewProgress.Value = 0;
        Progress<(int Done, int Total)> progress = new(value =>
        {
            if (_reviewRun == run && _finishedReview is null)
            {
                ReviewPage.ReviewProgress.IsVisible = true;
                ReviewPage.ReviewProgress.Value = 100.0 * value.Done / value.Total;
                ReviewPage.ReviewStatus.Text = value.Done == 0 ? Translate("StockfishCheckingGame")
                    : Translate("StockfishCheckedPositions", value.Done, value.Total);
            }
        });

        try
        {
            int depth = (int)(ReviewPage.ReviewDepthChoice.Value ?? GameReview.DefaultDepth);
            (GameReview review, bool fromCache) = await Model.ReviewCompletedGameAsync(game, depth, progress);
            if (_reviewRun != run)
                return;

            _finishedReview = review;
            _reviewMistakes = review.Mistakes;
            ReviewPage.ReviewStatus.Text = review.Mistakes.Length == 0 ? Translate("NoClearMistakes")
                : fromCache ? Translate("SavedStockfishReview") : Translate("StockfishReviewSaved");
            BuildReviewTimeline(review);
            ReviewPage.ReviewLayout.IsVisible = true;
            if (review.Mistakes.Length > 0)
            {
                int index = Array.FindIndex(_reviewMistakes, mistake => mistake.Ply == practicePly);
                int turningPoint = findBetterMoves ? FindTurningPoint(0) : -1;
                if (turningPoint >= 0)
                {
                    StartTurningPoint(turningPoint);
                }
                else if (selectedPly is int ply)
                {
                    ShowTimelinePly(ply);
                }
                else
                {
                    ShowMistake(Math.Max(index, 0));
                    if (index >= 0)
                        StartReviewPractice();
                }

                await LoadSavedPracticeMarkersAsync(game.Id, run);
            }
            else
            {
                ShowTimelinePly(selectedPly ?? 1);
            }
        }
        catch (OperationCanceledException)
        {
            if (_reviewRun == run)
                ReviewPage.ReviewStatus.Text = Translate("ReviewStopped");
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (_reviewRun == run)
            {
                if (selectedPly is int ply)
                {
                    ReviewPage.ReflectFirstCheckBox.IsChecked = true;
                    ShowReflection(game, ply);
                }

                ReviewPage.ReviewStatus.Text = Model.HasReviewEngine ? Translate("ReviewCouldNotFinish")
                    : Translate("InstallStockfishForReview");
            }
        }
        finally
        {
            if (_reviewRun == run)
            {
                ReviewPage.ReviewProgress.IsVisible = false;
                ReviewPage.ReviewSearchOptions.IsVisible = _mistakePractice is null && Model.HasReviewEngine;
                RefreshReviewSearchButton();
            }
        }
    }

    private void CloseReview_Click(object? sender, RoutedEventArgs e) => BackFromReview();

    private void BackFromReview()
    {
        if ((_mistakePractice is not null || _refutation is not null) && _savedPracticeItem is null)
            ShowMistake(_reviewIndex);
        else
            CloseReview();
    }

    private void CloseReview()
    {
        _ = SaveCurrentReviewNoteAsync();
        ResetReviewReflection();
        _reviewRun++;
        Model.CancelGameReview();
        _reviewGame = null;
        _savedPracticeItem = null;
        _finishedReview = null;
        ResetReviewPractice();
        Refresh();
        if (HomeDestinationPage.SavedPracticeLibrary.IsVisible)
            _ = LoadSavedPracticeAsync();

        if (Model.IsHome)
            (HomePage.IsVisible ? HomePage.HomeAnalyzeButton : HomeDestinationPage.CloseHomeDestinationButton).Focus();
        else
            PlayScroll.ReviewCompletedButton.Focus();
    }

    private void PreviousMistake_Click(object? sender, RoutedEventArgs e) => ShowMistake(_reviewIndex - 1);

    private void NextMistake_Click(object? sender, RoutedEventArgs e) => ShowMistake(_reviewIndex + 1);

    private void ShowMistake(int index)
    {
        if (index < 0 || index >= _reviewMistakes.Length)
            return;

        ResetReviewPractice();
        _reviewIndex = index;
        _reviewPosition = ReviewPosition.Before;
        ReviewMistake mistake = _reviewMistakes[index];
        ReviewPage.ReviewCount.Text = Translate("ReviewMistakeCounter", index + 1, _reviewMistakes.Length,
            mistake.Before.FullmoveNumber, ColorName(mistake.Before.SideToMove));
        ReviewPage.ReviewReason.Text = ReviewExplanation(AnalysisAt(mistake.Ply)) ?? LessonText.Translate(mistake.Reason);
        ReviewPage.ReviewPlayedMove.Text = Translate("ReviewPlayedMove", mistake.PlayedNotation);
        ReviewPage.ReviewBetterMove.Text = null;
        SelectTimelinePly(mistake.Ply);
        ReviewPage.ReviewPreviousButton.IsEnabled = index > 0;
        ReviewPage.ReviewNextButton.IsEnabled = index < _reviewMistakes.Length - 1;
        RefreshReviewPractice();
    }

    private void ReviewPosition_Click(object? sender, RoutedEventArgs e)
    {
        if (_reviewIndex >= 0 && _mistakePractice is null && sender is Button { Tag: string tag } && Enum.TryParse(tag, out ReviewPosition position))
        {
            _reviewPosition = position;
            PaintReviewBoard(_reviewMistakes[_reviewIndex]);
        }
    }

    private void CreateReviewSquares()
    {
        for (int index = 0; index < 64; index++)
        {
            int row = index / 8;
            int column = index % 8;
            string name = string.Concat((char)('a' + column), (char)('8' - row));
            bool light = (row + column) % 2 == 0;
            Image piece = new() { Stretch = Stretch.Uniform, Margin = new Thickness(2) };
            Border highlight = new();
            Grid cell = new() { IsHitTestVisible = false };
            cell.Children.Add(highlight);
            cell.Children.Add(piece);
            if (column == 0)
                AddAssessmentCoordinate(cell, name[1..], HorizontalAlignment.Left, VerticalAlignment.Top, light);
            if (row == 7)
                AddAssessmentCoordinate(cell, name[..1], HorizontalAlignment.Right, VerticalAlignment.Bottom, light);

            Button button = new() { Theme = (ControlTheme)Resources["ChessSquare"]!, Content = cell, Tag = index };
            button.Click += ReviewSquare_Click;
            AutomationProperties.SetAutomationId(button, $"review-square-{name}");
            ReviewPage.ReviewBoard.Children.Add(button);
            _reviewSquares.Add(new(name, light, button, highlight, piece));
        }
    }

    private void PaintReviewBoard(ReviewMistake mistake)
    {
        if (_refutation is { } refutation)
        {
            PaintReviewPosition(refutation.Position, refutation.LastMove,
                Translate("RefutationAfterMove", refutation.LastMoveNotation ?? mistake.PlayedNotation));
            RefreshMoveAnalysis(mistake.Ply);
            return;
        }

        (ChessPosition position, string? move, string caption) = _mistakePractice is { } practice
            ? (practice.Position, practice.Attempt?.Uci, practice.AttemptNotation is { } attempt
                ? Translate("ReviewAfterYourMove", attempt) : Translate("ToMove", SideName(practice.Position.SideToMove)))
            : _reviewPosition switch
            {
                ReviewPosition.Played => (mistake.PlayedPosition, mistake.Played, Translate("ReviewAfterPlayedMove", mistake.PlayedNotation)),
                ReviewPosition.Better => (mistake.BetterPosition, mistake.Better, Translate("ReviewAfterStockfishMove", mistake.BetterNotation)),
                _ => (mistake.Before, null, Translate("ToMove", SideName(mistake.Before.SideToMove)))
            };
        PaintReviewPosition(position, move, caption, _reviewPosition == ReviewPosition.Better);
        RefreshMoveAnalysis(mistake.Ply);
        ReviewPage.ReviewBeforeButton.Classes.Set("primary", _reviewPosition == ReviewPosition.Before);
        ReviewPage.ReviewPlayedButton.Classes.Set("primary", _reviewPosition == ReviewPosition.Played);
        ReviewPage.ReviewBetterButton.Classes.Set("primary", _reviewPosition == ReviewPosition.Better);
    }

    private void PaintReviewPosition(ChessPosition position, string? move, string caption, bool better = false)
    {
        _reviewSparringPosition = position.Fen;
        ReviewPage.SparReviewPositionButton.IsVisible = _reviewGame is not null && !better && _refutation is null && _mistakePractice is null
            && Model.Engines.Any(engine => engine.FromPosition is not null);
        ReviewPage.SparReviewStatus.IsVisible = false;
        if (_reviewSquares.Count == 0)
            CreateReviewSquares();
        if (_boardTheme is not { } theme)
            return;

        ReviewPage.ReviewBoardCaption.Text = caption;
        string? solution = _betterMoveSession && _reviewRevealed && _reviewIndex >= 0 ? _reviewMistakes[_reviewIndex].Better : null;
        ReviewPage.ReviewArrows.SetMoves(false, null, solution, null);
        char[] pieces = position.ReadPieces();
        string? hintedSquare = BetterMoveHintSquare;
        for (int index = 0; index < _reviewSquares.Count; index++)
        {
            ReviewSquare square = _reviewSquares[index];
            square.Button.IsHitTestVisible = CanSubmitReviewMove || CanSubmitRefutationMove;
            square.Button.IsEnabled = _practicePromotions.Length == 0 && _betterMoveSearch is null && _refutationSearch is null;
            square.Button.Background = TileBrush(square.Light ? theme.Light : theme.Dark);
            square.Piece.Source = PieceImage(pieces[index]);
            bool selected = square.Name == _practiceSource;
            bool hinted = square.Name == hintedSquare;
            square.Highlight.Background = selected ? _selectedTint
                : move is not null && (square.Name == move[..2] || square.Name == move[2..4])
                    ? better ? _coachTint : _previousMoveTint
                    : hinted ? _coachTint : null;
            AutomationProperties.SetName(square.Button, $"{square.Name}, {PieceName(pieces[index])}{(selected ? Translate("SelectedSquare") : "")}{(hinted ? Translate("BetterMoveSquareLabel") : "")}");
        }
    }

    #endregion
}
