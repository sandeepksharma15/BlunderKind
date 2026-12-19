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
    #region Fields

    private enum IntroductionStep
    {
        Welcome,
        Practice,
        Opponent,
        Assessment
    }

    private static readonly string[] _experienceChoices = [Translate("NewToChess"), Translate("KnowChessRules"), Translate("PlayChessRegularly")];
    private IntroductionStep _introductionStep;
    private bool _practiceSelected;
    private bool _practiceComplete;

    #endregion

    #region Methods

    private void RefreshIntroduction()
    {
        bool visible = Model.IsIntroductionOpen && !Model.IsStarting;
        bool opened = visible && !IntroductionPage.IsVisible;
        IntroductionPage.IsVisible = visible;
        if (!visible)
            return;

        if (opened)
        {
            _introductionStep = IntroductionStep.Welcome;
            _practiceSelected = _practiceComplete = false;
            _assessment = null;
            IntroductionPage.IntroductionExperience.ItemsSource = _experienceChoices;
            IntroductionPage.IntroductionExperience.SelectedIndex = 0;
            IntroductionPage.Offset = default;
            Dispatcher.UIThread.Post(() =>
            {
                if (IntroductionPage.IsVisible)
                    IntroductionPage.IntroductionNext.Focus();
            });
        }

        bool welcome = _introductionStep == IntroductionStep.Welcome;
        bool practice = _introductionStep == IntroductionStep.Practice;
        bool opponent = _introductionStep == IntroductionStep.Opponent;
        bool assessing = _introductionStep == IntroductionStep.Assessment;
        bool hasResult = _assessment?.IsComplete == true;
        IntroductionPage.IntroductionWizard.IsVisible = welcome;
        IntroductionPage.IntroductionPractice.IsVisible = practice;
        IntroductionPage.IntroductionRecommendation.IsVisible = opponent && Model.CanPlayComputer;
        IntroductionPage.IntroductionBack.IsVisible = !welcome;
        IntroductionPage.IntroductionBack.Content = assessing ? Translate("SkipAssessment") : Translate("Back");
        IntroductionPage.IntroductionSkip.IsVisible = !assessing;
        IntroductionPage.IntroductionSkip.IsEnabled = IntroductionPage.IntroductionBack.IsEnabled = !Model.IsDismissingIntroduction;
        IntroductionPage.IntroductionNext.IsEnabled = !Model.IsDismissingIntroduction && (!assessing || _assessment?.Answer is not null);
        IntroductionPage.IntroductionNext.Content = opponent ? Translate("SetUpGame") : assessing && _assessment?.Number == SkillAssessment.Total
            ? Translate("SeeRecommendation") : Translate("Next");
        IntroductionPage.AssessmentPanel.IsVisible = assessing;
        IntroductionPage.AssessmentSummary.IsVisible = opponent && hasResult;
        IntroductionPage.IntroductionExperience.IsVisible = IntroductionPage.IntroductionExperienceLabel.IsVisible = !hasResult;
        IntroductionPage.StartAssessment.IsVisible = opponent && !hasResult;

        (IntroductionPage.IntroductionTitle.Text, IntroductionPage.IntroductionDescription.Text) = _introductionStep switch
        {
            IntroductionStep.Welcome => (Translate("WelcomeToBlunderKind"),
                Translate("IntroductionWelcome")),
            IntroductionStep.Practice => (Translate("TryYourFirstMove"),
                Translate("IntroductionPawnLesson")),
            IntroductionStep.Assessment => (Translate("PracticePositionCounter", _assessment!.Number, SkillAssessment.Total),
                Translate("PuzzleSideAndGoal", SideName(ChessColor.White), LessonText.Translate(_assessment.Prompt))),
            _ when hasResult => (Translate("AssessmentResult"), Translate("AssessmentResultHelp")),
            _ => (Translate("ChooseFirstGame"), Model.CanPlayComputer
                ? Translate("IntroductionStockfishHelp")
                : Model.Engines.Count > 0 ? Translate("IntroductionLocalEngineHelp")
                : Translate("IntroductionEngineSettingsHelp"))
        };

        if (practice)
            RefreshPawnPractice();
        if (opponent)
        {
            if (_assessment is { IsComplete: true } result)
                IntroductionPage.AssessmentSummary.Text = Translate("AssessmentScore", result.CorrectCount, SkillAssessment.Total);

            RefreshRecommendedOpponent();
        }
    }

    private void RefreshPawnPractice()
    {
        if (_boardTheme is { } theme)
        {
            IntroductionPage.PracticeE2.Background = IntroductionPage.PracticeE4.Background = TileBrush(theme.Light);
            IntroductionPage.PracticeE3.Background = TileBrush(theme.Dark);
        }

        IntroductionPage.PracticeStartPiece.Source = _practiceComplete ? null : PieceImage('P');
        IntroductionPage.PracticeDestinationPiece.Source = _practiceComplete ? PieceImage('P') : null;
        IntroductionPage.PracticeE2.IsEnabled = !_practiceComplete;
        IntroductionPage.PracticeE4.IsEnabled = _practiceSelected && !_practiceComplete;
        IntroductionPage.PracticeSelection.IsVisible = _practiceSelected && !_practiceComplete;
        IntroductionPage.PracticeHint.Text = _practiceComplete ? Translate("IntroductionPawnMoved")
            : _practiceSelected ? Translate("IntroductionSelectE4")
            : Translate("IntroductionSelectE2");
    }

    private StockfishOpponent RecommendedOpponent => _assessment is { IsComplete: true } result
        ? result.Recommendation : StockfishOpponent.Find(IntroductionPage.IntroductionExperience.SelectedIndex switch
        {
            1 => "pippin-thimble",
            2 => "calder-slate",
            _ => "mira-moss"
        })!;

    private void RefreshRecommendedOpponent()
    {
        StockfishOpponent opponent = RecommendedOpponent;
        IntroductionPage.RecommendedName.Text = opponent.Name;
        IntroductionPage.RecommendedDifficulty.Text = LessonText.DescribeOpponent(opponent);
        IntroductionPage.RecommendedPortrait.Source = Artwork($"Opponents/{opponent.Id}.jpg");
    }

    private void IntroductionExperience_Changed(object? sender, SelectionChangedEventArgs e)
        => RefreshRecommendedOpponent();

    private void PracticeE2_Click(object? sender, RoutedEventArgs e)
    {
        _practiceSelected = true;
        RefreshPawnPractice();
        IntroductionPage.PracticeE4.Focus();
    }

    private void PracticeE4_Click(object? sender, RoutedEventArgs e)
    {
        _practiceComplete = true;
        RefreshPawnPractice();
        IntroductionPage.IntroductionNext.Focus();
    }

    private void ReplayIntroduction_Click(object? sender, RoutedEventArgs e)
    {
        if (_savingAppearance)
            return;

        _checkingEngines?.Cancel();
        _downloadingEngine?.Cancel();
        Model.OpenIntroduction();
    }

    private async void IntroductionNext_Click(object? sender, RoutedEventArgs e)
    {
        if (_introductionStep == IntroductionStep.Assessment)
        {
            AdvanceAssessment();
            return;
        }

        if (_introductionStep == IntroductionStep.Opponent)
        {
            await CloseIntroductionAsync(setUpGame: true);
            return;
        }

        _introductionStep++;
        RefreshIntroduction();
        IntroductionPage.Offset = default;
    }

    private void IntroductionBack_Click(object? sender, RoutedEventArgs e)
    {
        if (_introductionStep == IntroductionStep.Assessment)
        {
            SkipAssessment();
            return;
        }

        if (_introductionStep == IntroductionStep.Welcome)
            return;

        _introductionStep--;
        RefreshIntroduction();
        IntroductionPage.Offset = default;
        if (!IntroductionPage.IntroductionBack.IsVisible)
            IntroductionPage.IntroductionNext.Focus();
    }

    private async void IntroductionSkip_Click(object? sender, RoutedEventArgs e)
        => await CloseIntroductionAsync(setUpGame: false);

    private async Task CloseIntroductionAsync(bool setUpGame)
    {
        if (!await Model.DismissIntroductionAsync())
            return;

        if (HomeDestinationPage.IsVisible)
            HomeDestinationPage.CloseHomeDestinationButton.Focus();
        else
            (Model.IsHome ? HomePage.HomeNewGameButton : Header.NewGameButton).Focus();
        if (!setUpGame)
            return;

        Model.RequestNewGame();
        _modeChoices[(int)(Model.Engines.Count > 0 ? GameModeChoice.Computer : GameModeChoice.Local)].IsChecked = true;
        if (Model.FindEngine(ComputerEngine.StockfishId) is { } stockfish)
        {
            GameOptions.OpponentEnginePicker.SelectedItem = stockfish;
            SelectNewGameOpponent(RecommendedOpponent);
        }
    }

    #endregion
}
