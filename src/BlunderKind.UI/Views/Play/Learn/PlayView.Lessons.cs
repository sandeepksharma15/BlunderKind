using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using BlunderKind.Application;
using BlunderKind.Domain;
using BlunderKind.Training;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private sealed record TacticalPieceOption(TacticalPiece? Piece, string Label)
    {
        public override string ToString() => Label;
    }

    private static readonly TacticalPieceOption[] _tacticalPieces =
    [
        new(null, Translate("AllPieces")),
        new(TacticalPiece.Queen, Capitalize(Translate("Queen"))),
        new(TacticalPiece.Rook, Capitalize(Translate("Rook"))),
        new(TacticalPiece.Bishop, Capitalize(Translate("Bishop"))),
        new(TacticalPiece.Knight, Capitalize(Translate("Knight")))
    ];

    private readonly List<TrainingSquare> _lessonSquares = [];
    private ChessLessonSession? _lessonSession;
    private string? _lessonSource;
    private ChessMove[] _lessonPromotions = [];
    private Button? _lessonReturnButton;

    private void FirstChessLessons_Click(object? sender, RoutedEventArgs e)
        => OpenLessonTrack(Translate("FirstChessLessons"), FirstChessLessons.All, HomeDestinationPage.FirstChessLessonsButton);

    private void RulesChessLessons_Click(object? sender, RoutedEventArgs e)
        => OpenLessonTrack(Translate("RulesChessLessons"), RulesChessLessons.All, HomeDestinationPage.RulesChessLessonsButton);

    private void BeginningStrategy_Click(object? sender, RoutedEventArgs e)
        => OpenLessonTrack(Translate("BeginningStrategy"), BeginningStrategyLessons.All, HomeDestinationPage.BeginningStrategyButton);

    private void MatingVisualization_Click(object? sender, RoutedEventArgs e)
        => OpenLessonTrack(Translate("MatingVisualization"), MatingVisualizationLessons.All, HomeDestinationPage.MatingVisualizationButton);

    private void PawnEndgames_Click(object? sender, RoutedEventArgs e)
        => OpenLessonTrack(Translate("PawnEndgames"), PawnEndgameLessons.All, HomeDestinationPage.PawnEndgamesButton);

    private void PuzzlePacks_Click(object? sender, RoutedEventArgs e)
        => OpenLessonTrack(Translate("PuzzlePacks"), LicensedPuzzlePacks.All, HomeDestinationPage.PuzzlePacksButton);

    private void TacticalDrills_Click(object? sender, RoutedEventArgs e)
    {
        LessonPage.TacticalPiecePicker.ItemsSource = _tacticalPieces;
        LessonPage.TacticalPiecePicker.SelectedIndex = 0;
        OpenLessonTrack(Translate("TacticalDrills"), TacticalChessDrills.ForPiece(), HomeDestinationPage.TacticalDrillsButton);
    }

    private void TacticalPiecePicker_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (_lessonReturnButton == HomeDestinationPage.TacticalDrillsButton && LessonPage.TacticalPiecePicker.SelectedItem is TacticalPieceOption option)
        {
            _trackedLessonKey = TrackKey(_lessonReturnButton);
            SelectLessonList(TacticalChessDrills.ForPiece(option.Piece));
        }
    }

    private void OpenLessonTrack(string title, IReadOnlyList<ChessLesson> lessons, Button returnButton, ChessLesson? selected = null)
    {
        if (returnButton != HomeDestinationPage.RepertoireTrainingButton)
            CancelRepertoireTrainingLoad();
        if (_personalPuzzleSession is null)
            CancelPersonalPuzzleLoad();

        if (_lessonSquares.Count == 0)
            CreateTrainingSquares(LessonPage.LessonSquares, _lessonSquares, LessonSquare_Click, "lesson");

        _lessonReturnButton = returnButton;
        _trackedLessonKey = TrackKey(returnButton);
        LessonPage.LessonTrackTitle.Text = title;
        LessonPage.LessonPicker.IsVisible = returnButton != HomeDestinationPage.RepertoireTrainingButton
            && _personalPuzzleSession is null;
        LessonPage.TacticalPiecePicker.IsVisible = returnButton == HomeDestinationPage.TacticalDrillsButton;
        LessonPage.FenChallengeSetup.IsVisible = returnButton == HomeDestinationPage.FenChallengesButton;
        SelectLessonList(lessons, selected);

        LessonPage.Offset = default;
        Refresh();
        LessonPage.CloseLessonButton.Content = Translate(_homeDestination == "Progress" ? "BackToProgress" : "BackToLearn");
        LessonPage.CloseLessonButton.Focus();
    }

    private void SelectLessonList(IReadOnlyList<ChessLesson> lessons, ChessLesson? selected = null)
    {
        LessonPage.LessonPicker.ItemTemplate ??= new FuncDataTemplate<ChessLesson>((lesson, _) =>
            new TextBlock { Text = lesson is null ? null : LessonText.Translate(lesson.Title), TextWrapping = TextWrapping.Wrap });
        LessonPage.LessonPicker.ItemsSource = lessons;
        LessonPage.LessonPicker.SelectedItem = selected ?? lessons[0];
    }

    private void CloseLesson_Click(object? sender, RoutedEventArgs e) => CloseLesson();

    private void CloseLesson()
    {
        CancelFenChallengeImport();
        _lessonSession = null;
        _trackedLessonKey = null;
        _repertoireSession = null;
        _personalPuzzleSession = null;
        ClearLessonSelection();
        LessonPage.LessonPicker.ItemsSource = null;
        Refresh();
        (HomePage.IsVisible ? HomePage.HomeLearnButton : _lessonReturnButton)?.Focus();
        _lessonReturnButton = null;
    }

    private void SizeLesson(double width)
    {
        bool wide = width >= 650;
        double size = Math.Clamp(width - (wide ? 330 : 38), 1, wide ? 360 : 315);
        LessonPage.LessonBoardFrame.Width = LessonPage.LessonBoardFrame.Height = size;
        LessonPage.LessonLayout.ColumnDefinitions = [with(wide ? "Auto,*" : "*")];
        LessonPage.LessonLayout.RowDefinitions = [with(wide ? "Auto" : "Auto,Auto")];
        Grid.SetColumn(LessonPage.LessonActions, wide ? 1 : 0);
        Grid.SetRow(LessonPage.LessonActions, wide ? 0 : 1);
    }

    private void LessonPicker_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (LessonPage.LessonPicker.SelectedItem is ChessLesson lesson)
            ShowLesson(lesson);
    }

    private void ShowLesson(ChessLesson lesson)
    {
        LessonProgress? progress = _trackedLessonKey is { } key ? ReadLessonProgress(key, lesson.Title) : null;
        _lessonSession = Model.OpenLesson(lesson, progress is { Completed: false } ? progress.NextExercise : 0);
        _ = RememberLessonProgressAsync(_lessonSession, answered: false);
        LessonPage.LessonInstruction.Text = LessonText.Translate(lesson.Instruction);
        ShowLessonExercise();
    }

    private void ShowLessonExercise()
    {
        if (_lessonSession is not { } session)
            return;

        ClearLessonSelection();
        bool previewReply = session.BeginRepertoireReply();
        RefreshLessonPrompt(session);
        LessonPage.RepertoireReviewStatus.Text = null;
        LessonPage.RepertoireReviewStatus.IsVisible = _repertoireSession is not null || _personalPuzzleSession is not null;
        if (_repertoireSession is { } cards)
        {
            LessonPage.LessonInstruction.Text = Translate("PracticePositionCounter", session.Index + 1, cards.Count);
            if (cards[session.Index].Previous is { Attempts: > 0 } previous)
                LessonPage.RepertoireReviewStatus.Text = RepertoireAccuracy(previous);
        }
        else if (session.Exercise is LessonPuzzle)
            LessonPage.LessonInstruction.Text = Translate("PuzzleCounterWithInstruction", session.Index + 1, session.Lesson.Exercises.Count,
                LessonText.Translate(session.Lesson.Instruction));
        LessonPage.LessonFeedback.Text = session.Exercise is LessonMove && !previewReply ? Translate("SelectPieceThenDestination") : null;
        LessonPage.LessonBoardFrame.IsVisible = session.Position is not null;
        LessonPage.LessonChoices.Children.Clear();
        if (session.Exercise is LessonChoice choice)
        {
            for (int index = 0; index < choice.Options.Count; index++)
            {
                Button option = new()
                {
                    Content = new TextBlock { Text = LessonText.Translate(choice.Options[index]), TextWrapping = TextWrapping.Wrap },
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Tag = index,
                    Classes = { "tool" }
                };
                AutomationProperties.SetAutomationId(option, $"lesson-option-{index + 1}");
                option.Click += LessonOption_Click;
                LessonPage.LessonChoices.Children.Add(option);
            }
        }

        RefreshLessonActions(session);
        PaintLessonBoard(session);
        if (previewReply)
            _ = PlayRepertoireReplyAsync(session, session.Index);
    }

    private void PaintLessonBoard(ChessLessonSession session)
    {
        if (session.Position is not { } position || _boardTheme is not { } theme)
            return;

        char[] pieces = session.PiecesHidden ? new char[64] : position.ReadPieces();
        for (int index = 0; index < _lessonSquares.Count; index++)
        {
            TrainingSquare square = _lessonSquares[index];
            char piece = pieces[index];
            bool selected = square.Name == _lessonSource;
            bool answer = session.Answered && session.Exercise is LessonSquare question && square.Name == question.Square;
            square.Button.Background = TileBrush(square.Light ? theme.Light : theme.Dark);
            square.Button.IsHitTestVisible = !session.Answered && !session.IsRepertoireReplyPending && session.Exercise is not LessonChoice;
            square.Piece.Source = PieceImage(piece);
            square.Highlight.Background = selected ? _selectedTint : answer ? _coachTint : null;
            string state = selected ? Translate("SelectedSquare") : answer ? Translate("AnswerSquare") : "";
            AutomationProperties.SetName(square.Button, $"{square.Name}, {PieceName(piece)}{state}");
        }
    }

    private void RefreshLessonPrompt(ChessLessonSession session)
    {
        LessonPage.LessonPrompt.Text = session.IsRepertoireReplyPending ? Translate("RepertoirePlayingReply")
            : session.StudyingDiagram ? Translate("StudyStartingBoard") : LessonText.Prompt(session.Exercise);
        LessonPage.VisualizationMoves.IsVisible = session.VisualizationMoves.Count > 0;
        LessonPage.VisualizationMoves.Text = string.Join("  ·  ", session.VisualizationMoves);
    }

    private static string Capitalize(string label) => char.ToUpperInvariant(label[0]) + label[1..];

    private void ToggleLessonDiagram_Click(object? sender, RoutedEventArgs e)
    {
        if (_lessonSession is not { Answered: false } session)
            return;

        if (session.StudyingDiagram)
            session.HideDiagram(static (side, notation) => Translate("VisualizationMove", ColorName(side), notation));
        else
            session.StudyDiagramAgain();

        LessonPage.LessonFeedback.Text = null;
        RefreshLessonPrompt(session);
        PaintLessonBoard(session);
        RefreshLessonActions(session);
        if (session.PiecesHidden && LessonPage.LessonChoices.Children.FirstOrDefault() is Button option)
            option.Focus();
        else
            LessonPage.ToggleLessonDiagram.Focus();
    }

    private void LessonOption_Click(object? sender, RoutedEventArgs e)
    {
        if (_lessonSession is { Answered: false } session && sender is Button { Tag: int index })
            CheckLessonAnswer(session, session.ChooseOption(index));
    }

    private void LessonSquare_Click(object? sender, RoutedEventArgs e)
    {
        if (_lessonSession is not { Answered: false, IsRepertoireReplyPending: false } session || sender is not Button { Tag: int index })
            return;

        string target = _lessonSquares[index].Name;
        if (session.Exercise is LessonChoice)
            return;

        if (session.Exercise is LessonSquare)
        {
            CheckLessonAnswer(session, session.ChooseSquare(target));
            return;
        }

        if (_lessonSource is { } source && source != target)
        {
            string coordinates = source + target;
            ChessMove[] matches = [.. session.LegalMoves.Where(move => move.Uci.StartsWith(coordinates, StringComparison.Ordinal))];
            if (matches.Length == 1)
            {
                CheckLessonAnswer(session, session.TryMove(matches[0]));
                return;
            }

            if (matches.Length > 1)
            {
                ShowLessonPromotionChoices(matches);
                return;
            }
        }

        ClearLessonPromotionChoices();
        _lessonSource = _lessonSource != target && session.LegalMoves.Any(move => move.Uci[..2] == target)
            ? target : null;
        LessonPage.LessonFeedback.Text = _lessonSource is null ? Translate("ChoosePieceThatCanMove") : Translate("SelectItsDestination");
        PaintLessonBoard(session);
    }

    private void ShowLessonPromotionChoices(ChessMove[] moves)
    {
        ClearLessonPromotionChoices();
        _lessonPromotions = moves;
        foreach (ChessMove move in moves)
        {
            string kind = PieceKind(move.Uci[^1]);
            Button choice = new()
            {
                Content = Capitalize(PieceLabel(move.Uci[^1])),
                Tag = move,
                Classes = { "tool" }
            };
            AutomationProperties.SetAutomationId(choice, $"lesson-promote-{kind}");
            choice.Click += LessonPromotion_Click;
            LessonPage.LessonPromotionChoices.Children.Add(choice);
        }

        LessonPage.LessonPromotionChoices.IsVisible = true;
        LessonPage.LessonFeedback.Text = Translate("ChoosePromotionPiece");
        ((Button)LessonPage.LessonPromotionChoices.Children[0]).Focus();
    }

    private void LessonPromotion_Click(object? sender, RoutedEventArgs e)
    {
        if (_lessonSession is { Answered: false } session && sender is Button { Tag: ChessMove move }
            && _lessonPromotions.Contains(move))
        {
            CheckLessonAnswer(session, session.TryMove(move));
        }
    }

    private void ClearLessonSelection()
    {
        _lessonSource = null;
        ClearLessonPromotionChoices();
    }

    private void ClearLessonPromotionChoices()
    {
        if (_lessonPromotions.Length == 0)
            return;

        _lessonPromotions = [];
        LessonPage.LessonPromotionChoices.IsVisible = false;
        LessonPage.LessonPromotionChoices.Children.Clear();
    }

    private void CheckLessonAnswer(ChessLessonSession session, bool correct)
    {
        _ = GradeRepertoireCardAsync(session, correct);
        _ = GradePersonalPuzzleAsync(session, correct);
        if (correct && !session.Answered)
        {
            ClearLessonSelection();
            LessonPage.LessonFeedback.Text = Translate("CorrectFindNextMove");
            PaintLessonBoard(session);
            return;
        }

        LessonPage.LessonFeedback.Text = correct ? Translate("CorrectWithExplanation", LessonText.Explanation(session.Exercise))
            : session.Exercise is RepertoireExercise ? Translate("RepertoireOutOfBook", LessonText.Explanation(session.Exercise))
            : Translate("TryAgain");
        if (correct)
            FinishLessonExercise(session);
    }

    private void RevealLessonAnswer_Click(object? sender, RoutedEventArgs e)
    {
        if (_lessonSession is not { Answered: false, IsRepertoireReplyPending: false } session)
            return;

        _ = GradeRepertoireCardAsync(session, recalled: false);
        _ = GradePersonalPuzzleAsync(session, recalled: false);
        session.Reveal();
        LessonPage.LessonFeedback.Text = LessonText.Explanation(session.Exercise);
        FinishLessonExercise(session);
    }

    private void FinishLessonExercise(ChessLessonSession session)
    {
        _ = RememberLessonProgressAsync(session, answered: true);
        ClearLessonSelection();
        if (session.Exercise is LessonChoice choice && LessonPage.LessonChoices.Children[choice.Answer] is Button answer)
            answer.Classes.Add("primary");

        PaintLessonBoard(session);
        RefreshLessonActions(session);
        LessonPage.NextLessonExercise.Focus();
    }

    private void RefreshLessonActions(ChessLessonSession session)
    {
        LessonPage.ToggleLessonDiagram.IsVisible = session.Exercise is LessonVisualization && !session.Answered;
        LessonPage.ToggleLessonDiagram.Content = session.StudyingDiagram ? Translate("HidePieces") : Translate("StudyStartingBoardAgain");
        LessonPage.RevealLessonAnswer.IsVisible = !session.Answered && !session.StudyingDiagram && !session.IsRepertoireReplyPending;
        LessonPage.NextLessonExercise.IsVisible = session.Answered;
        bool scheduledPractice = _repertoireSession is not null || _personalPuzzleSession is not null;
        bool hasNextLesson = LessonPage.LessonPicker.SelectedIndex + 1 < LessonPage.LessonPicker.ItemCount;
        LessonPage.NextLessonExercise.Content = (scheduledPractice, session.Exercise is LessonPuzzle,
            session.IsLastExercise, hasNextLesson) switch
        {
            (true, _, false, _) => Translate("NextPosition"),
            (true, _, true, _) => Translate("FinishPractice"),
            (_, true, false, _) => Translate("NextPuzzle"),
            (_, true, true, true) => Translate("NextPack"),
            (_, true, true, false) => Translate("FinishPacks"),
            (_, _, false, _) => Translate("NextQuestion"),
            (_, _, true, true) => Translate("NextLesson"),
            _ => Translate("FinishTrack")
        };
        LessonPage.LessonChoices.IsVisible = !session.StudyingDiagram;
        LessonPage.LessonChoices.IsEnabled = !session.Answered;
    }

    private void NextLessonExercise_Click(object? sender, RoutedEventArgs e)
    {
        if (_lessonSession is not { Answered: true } session)
            return;

        if (session.Advance())
            ShowLessonExercise();
        else if (LessonPage.LessonPicker.SelectedIndex + 1 < LessonPage.LessonPicker.ItemCount)
            LessonPage.LessonPicker.SelectedIndex++;
        else
        {
            CloseLesson();
            return;
        }

        if (session.StudyingDiagram)
            LessonPage.ToggleLessonDiagram.Focus();
        else if (LessonPage.LessonChoices.Children.FirstOrDefault() is Button option)
            option.Focus();
        else if (LessonPage.LessonBoardFrame.IsVisible)
            _lessonSquares[0].Button.Focus();
    }
}
