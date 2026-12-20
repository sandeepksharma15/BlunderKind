using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using BlunderKind.Application;
using BlunderKind.Domain;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    #region Fields

    private static readonly TimeOption[] _timeOptions =
    [
        new(ChessTimeControl.Untimed, Translate("Untimed")),
        new(ChessTimeControl.Bullet, Translate("Bullet1Min")),
        new(ChessTimeControl.BlitzWithIncrement, Translate("NewGameBlitz32")),
        new(ChessTimeControl.Blitz, Translate("Blitz5Min3Sec")),
        new(ChessTimeControl.Rapid, Translate("Rapid10Min")),
        new(ChessTimeControl.RapidWithIncrement, Translate("NewGameRapid105")),
        new(ChessTimeControl.LongRapidWithIncrement, Translate("NewGameRapid1510")),
        new(ChessTimeControl.RapidWithDelay, Translate("Rapid15Min5SecDelay")),
        new(ChessTimeControl.Classical, Translate("Classical30Min")),
        new(ChessTimeControl.ClassicalTournament, Translate("ClassicalTournament")),
        new(ChessTimeControl.Custom, Translate("Custom"))
    ];

    private readonly DispatcherTimer _clockTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private IReadOnlyList<ChessGameSave>? _shownSaves;
    private IPointer? _dragPointer;
    private Point _dragOrigin;
    private int _dragIndex;
    private bool _dragging;

    #endregion

    #region Methods

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_model is null)
            return;

        Model.Changed += Model_Changed;
        Model.ClockChanged += Model_ClockChanged;
        _clockTimer.Start();
        Dispatcher.UIThread.Post(() => _ = Model.InitializeAsync(), DispatcherPriority.Background);
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_model is not null)
        {
            Model.Changed -= Model_Changed;
            Model.ClockChanged -= Model_ClockChanged;
            _clockTimer.Stop();
            StopPieceSlide();
            CloseAvatarEditor();
            Model.CancelGameReview();
            CancelStudyAnalysis();
            ClearMateSearch();
            CancelFenChallengeImport();
            CancelRepertoireTrainingLoad();
            _loadingStudyLibrary?.Cancel();
            _loadingReviewLibrary?.Cancel();
            _loadingSavedPractice?.Cancel();
            _loadingHomeProgress?.Cancel();
            _checkingEngines?.Cancel();
            _eloProbe?.Cancel();
            _loadingSetupRating?.Cancel();
            _downloadingEngine?.Cancel();
            _addingEngine?.Cancel();
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void ConfigureMatchControls()
    {
        ConfigureNewGameControls();
        _clockTimer.Tick += (_, _) => Model.Tick();
    }

    private void Model_ClockChanged(object? sender, EventArgs e) => RefreshClocks();

    private void RefreshMatchSeats()
    {
        Grid.SetRow(PlayScroll.WhiteClockPanel, Model.IsFlipped ? 0 : 4);
        Grid.SetRow(PlayScroll.BlackClockPanel, Model.IsFlipped ? 4 : 0);
        SetSeat(ChessColor.White, PlayScroll.WhiteSeatPortrait, PlayScroll.WhiteSeatName, PlayScroll.WhiteSeatDetail);
        SetSeat(ChessColor.Black, PlayScroll.BlackSeatPortrait, PlayScroll.BlackSeatName, PlayScroll.BlackSeatDetail);
    }

    private void SetSeat(ChessColor color, Image portrait, TextBlock name, TextBlock detail)
    {
        GameSettings settings = Model.Settings;
        StockfishOpponent? opponent = null;
        LocalProfile? player = null;
        string? label = null;
        string subtitle = ColorName(color);
        if (settings.EngineMatch is { } match)
        {
            string id = color == ChessColor.White ? match.WhiteEngineId : match.BlackEngineId;
            label = Model.FindEngine(id)?.Name ?? id;
        }
        else if (settings.ComputerOpponent)
        {
            if (settings.PlayerColor == color)
            {
                player = Model.Profile;
                label = player?.Name;
            }
            else
            {
                opponent = Model.Opponent;
                label = opponent?.Name ?? Model.DescribeComputerEngine(settings);
                if (opponent is not null)
                {
                    string difficulty = opponent.PortraitId is not null ? OpponentRating(opponent)
                        : settings.OpponentVersion == 0 ? LessonText.Translate(opponent.Difficulty) : LessonText.DescribeOpponent(opponent);
                    subtitle = $"{ColorName(color)} · {difficulty}";
                }
                else if (settings.StockfishElo is { } strength)
                    subtitle = $"{ColorName(color)} · {strength.TargetElo} Elo";
            }
        }

        else if (color == ChessColor.White && Model.Profile is { Avatar.Kind: not ProfileAvatarKind.Default } active)
        {
            player = active;
            label = active.Name;
        }

        IImage? avatar = player is null ? null : ProfileAvatarSource(player.Avatar);
        portrait.Source = opponent is null ? avatar ?? PieceImage(color == ChessColor.White ? 'K' : 'k')
            : OpponentPortrait(opponent);
        portrait.Margin = opponent is null && avatar is null ? new Thickness(7) : default;
        name.Text = label ?? subtitle;
        detail.Text = subtitle;
        detail.IsVisible = label is not null;
        AutomationProperties.SetAutomationId(detail, opponent is not null ? "active-opponent-details"
            : color == ChessColor.White ? "white-seat-details" : "black-seat-details");
        AutomationProperties.SetAutomationId(name, opponent is not null ? "active-opponent"
            : color == ChessColor.White ? "white-seat-name" : "black-seat-name");
    }

    private void RefreshClocks()
    {
        ClockReading? clock = Model.Clock;
        PlayScroll.WhiteClockBadge.IsVisible = PlayScroll.BlackClockBadge.IsVisible = clock is not null;
        PlayScroll.WhiteClockPanel.BorderBrush = !Model.IsFinished && Model.IsWhiteTurn ? _accent : null;
        PlayScroll.BlackClockPanel.BorderBrush = !Model.IsFinished && !Model.IsWhiteTurn ? _accent : null;
        if (clock is not null)
        {
            PlayScroll.WhiteClock.Text = FormatClock(clock.White);
            PlayScroll.BlackClock.Text = FormatClock(clock.Black);
        }
    }

    private static string FormatClock(TimeSpan remaining)
    {
        int seconds = (int)Math.Ceiling(remaining.TotalSeconds);
        return $"{seconds / 60}:{seconds % 60:D2}";
    }

    private void RefreshSavedGames()
    {
        if (ReferenceEquals(_shownSaves, Model.SavedGames))
            return;

        _shownSaves = Model.SavedGames;
        DecisionOverlay.SavedGameChoices.Children.Clear();
        if (_shownSaves.Count == 0)
        {
            DecisionOverlay.SavedGameChoices.Children.Add(new TextBlock { Text = Translate("NoUnfinishedGames"), Foreground = _parchment });
            return;
        }

        foreach (ChessGameSave save in _shownSaves)
        {
            string mode = Model.DescribeGameMode(save.Settings);
            string control = DescribeTimeControl(save.Settings);
            Button resume = new()
            {
                Content = new TextBlock
                {
                    Text = $"{mode} · {control}\n{Translate("HalfMoveCount", save.Moves.Length)} · {save.UpdatedAt.LocalDateTime:g}",
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            resume.Classes.Add("tool");
            AutomationProperties.SetAutomationId(resume, $"resume-{save.Id:N}");
            resume.Click += (_, _) => Model.ResumeGame(save);
            DecisionOverlay.SavedGameChoices.Children.Add(resume);
        }
    }

    private async void SavedGames_Click(object? sender, RoutedEventArgs e) => await Model.OpenSavedGamesAsync();

    private void PauseEngineMatch_Click(object? sender, RoutedEventArgs e) => Model.ToggleEngineMatchPause();

    private void RetryEngine_Click(object? sender, RoutedEventArgs e) => Model.RetryComputer();

    private void Board_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (TryBeginCandidateArrow(e))
            return;

        PieceInputMode input = CurrentPieceInput;
        if (input == PieceInputMode.ClickOrTap || (e.Pointer.Type == PointerType.Mouse
            && e.GetCurrentPoint(PlayScroll.Squares).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed))
        {
            return;
        }

        Point position = e.GetPosition(PlayScroll.Squares);
        int index = SquareAt(position);
        if (_dragPointer is not null || _candidateArrowPointer is not null || index < 0 || !Model.CanStartDrag(SquareName(index)))
        {
            if (input == PieceInputMode.DragOnly)
                e.Handled = true;

            return;
        }

        StopPieceSlide();
        _dragPointer = e.Pointer;
        _dragOrigin = position;
        _dragIndex = index;
        _squares[index].Button.Focus(NavigationMethod.Pointer);
        e.Pointer.Capture(PlayScroll.Squares);
        e.Handled = true;
    }

    private void Board_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (TryPreviewCandidateArrow(e))
            return;

        if (_dragPointer != e.Pointer)
            return;

        Point position = e.GetPosition(PlayScroll.Squares);
        if (!_dragging)
        {
            Vector motion = position - _dragOrigin;
            if (motion.Length < 8)
                return;

            _dragging = true;
            string source = SquareName(_dragIndex);
            Model.BeginDrag(source);
            PlayScroll.DraggedPiece.Source = PieceImage(Model.PieceAt(source));
            PlayScroll.DraggedPiece.IsVisible = true;
            _squares[_dragIndex].Piece.Opacity = 0.35;
        }

        Canvas.SetLeft(PlayScroll.DraggedPiece, position.X - _pieceSize / 2);
        Canvas.SetTop(PlayScroll.DraggedPiece, position.Y - _pieceSize / 2);
        e.Handled = true;
    }

    private void Board_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (TryFinishCandidateArrow(e))
            return;

        if (_dragPointer != e.Pointer)
            return;

        int target = SquareAt(e.GetPosition(PlayScroll.Squares));
        string source = SquareName(_dragIndex);
        bool dragging = _dragging;
        ClearDrag();
        e.Pointer.Capture(null);
        e.Handled = true;
        if (!dragging && CurrentPieceInput != PieceInputMode.DragOnly && target >= 0 && SquareName(target) == source)
            Model.SelectSquare(source);
        else if (dragging && target >= 0 && Model.IsDestination(SquareName(target)))
        {
            _droppedPiece = source + SquareName(target);
            try
            {
                Model.SelectSquare(SquareName(target));
            }
            finally
            {
                _droppedPiece = null;
            }
        }
        else if (dragging)
            Model.Cancel();
    }

    private void Board_PointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_candidateArrowPointer == e.Pointer)
            ClearCandidateDrag();

        if (_dragPointer != e.Pointer)
            return;

        bool dragging = _dragging;
        ClearDrag();
        if (dragging)
            Model.Cancel();
    }

    private void ClearDrag()
    {
        _dragPointer = null;
        _dragging = false;
        PlayScroll.DraggedPiece.IsVisible = false;
        _squares[_dragIndex].Piece.Opacity = 1;
    }

    private int SquareAt(Point position)
    {
        Size size = PlayScroll.Squares.Bounds.Size;
        if (position.X < 0 || position.Y < 0 || position.X >= size.Width || position.Y >= size.Height)
            return -1;

        int row = (int)(position.Y * 8 / size.Height);
        int column = (int)(position.X * 8 / size.Width);
        return row * 8 + column;
    }

    private sealed record TimeOption(ChessTimeControl Control, string Label)
    {
        public override string ToString() => Label;
    }

    #endregion
}
