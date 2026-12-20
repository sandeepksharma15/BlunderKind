using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using BlunderKind.Application;
using BlunderKind.Domain;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private IReadOnlyList<ComputerMoveCandidate>? _shownPracticeLines;

    private void RefreshMatchCommands()
    {
        bool practice = Model.IsPractice;
        RefreshSparringStrength();
        PlayScroll.BlunderGuardToggle.IsEnabled = Model.CanUseBlunderGuard;
        PlayScroll.BlunderGuardToggle.IsChecked = Model.BlunderGuardEnabled;
        bool wasGuardVisible = PlayScroll.BlunderGuardPanel.IsVisible;
        PlayScroll.BlunderGuardPanel.IsVisible = Model.HasPendingGuardMove;
        PlayScroll.BlunderGuardStatus.Text = Model.HasPendingGuardMove
            ? Translate(Model.HasGuardWarning ? "GuardWarning" : "GuardChecking") : null;
        PlayScroll.AcceptGuardMoveButton.IsVisible = Model.HasGuardWarning;
        if (!wasGuardVisible && Model.HasPendingGuardMove)
            PlayScroll.DeclineGuardMoveButton.Focus();
        PlayScroll.CoachModeText.Text = practice ? Translate("Practice") : Model.Settings.EngineMatch is null ? Translate("Unassisted") : Translate("EngineMatch");
        PlayScroll.CoachOptions.IsVisible = practice;
        PlayScroll.BoardArrowHelp.IsVisible = OperatingSystem.IsWindows() || OperatingSystem.IsLinux();
        PlayScroll.LegalMarkersButton.IsChecked = Model.ShowLegalMarkers;
        PlayScroll.AttackHeatmapToggle.IsChecked = AttackHeatmapEnabled;
        PlayScroll.HangingPiecesToggle.IsChecked = HangingPiecesEnabled;
        PlayScroll.AttackHeatmapToggle.IsEnabled = PlayScroll.HangingPiecesToggle.IsEnabled = !_savingAppearance;
        PlayScroll.BlunderAlertsButton.IsChecked = Model.BlunderAlertsEnabled;
        PlayScroll.BlunderAlertsButton.IsEnabled = Model.CanUseBlunderAlerts;
        PlayScroll.PracticeAnalysisToggle.IsChecked = Model.PracticeAnalysisEnabled;
        PlayScroll.PracticeAnalysisToggle.IsEnabled = Model.CanAnalyzePractice;
        RefreshPracticeLines();
        PlayScroll.BlunderAlertText.Text = Model.BlunderAlert;
        PlayScroll.BlunderAlertPanel.IsVisible = Model.BlunderAlert is not null;
        PlayScroll.QuickHintButton.IsEnabled = Model.CanAskCoach;
        PlayScroll.AdviceButton.IsEnabled = Model.CanAskAdvice;
        PlayScroll.CoachStatus.Text = Model.CoachMessage ?? (practice
            ? Translate("CoachPrompt")
            : Translate("CoachingDisabled"));

        PlayScroll.TakeBackButton.IsVisible = practice && Model.Settings.TimeControl == ChessTimeControl.Untimed;
        PlayScroll.TakeBackButton.IsEnabled = Model.CanTakeBack;
        PlayScroll.SwapSidesButton.IsVisible = PlayScroll.TakeBackButton.IsVisible && Model.Settings.ComputerOpponent;
        PlayScroll.SwapSidesButton.IsEnabled = Model.CanSwapSides;
        PlayScroll.ChooseComputerMoveButton.IsVisible = practice && Model.Settings.ComputerOpponent && !Model.IsFinished;
        PlayScroll.ChooseComputerMoveButton.IsEnabled = Model.CanRequestComputerMove;
        PlayScroll.ChooseComputerMoveButton.Content = Model.IsComputerMoveRequested ? Translate("LetComputerChoose") : Translate("ChooseComputerMove");
        PlayScroll.ResignButton.IsVisible = Model.CanResign;
        PlayScroll.OfferDrawButton.IsVisible = Model.CanResign;
        PlayScroll.OfferDrawButton.IsEnabled = Model.CanOfferDraw;
        PlayScroll.ClaimDrawButton.IsVisible = Model.CanClaimDraw;
        PlayScroll.AssessDestinationsButton.IsVisible = Model.HasAssistedAnalysis && !Model.IsFinished;
        PlayScroll.AssessDestinationsButton.IsEnabled = Model.CanAssessDestinations;
        PlayScroll.DestinationFeedbackText.Text = Model.DestinationStatus;
        PlayScroll.DestinationFeedbackText.IsVisible = Model.DestinationStatus is not null;
    }

    private void ChooseComputerMove_Click(object? sender, RoutedEventArgs e) => Model.ToggleComputerMoveRequest();

    private async void QuickHint_Click(object? sender, RoutedEventArgs e) => await Model.AskCoachAsync(showMove: false);

    private async void Advice_Click(object? sender, RoutedEventArgs e) => await Model.AskCoachAsync(showMove: true);

    private void LegalMarkers_Click(object? sender, RoutedEventArgs e) => Model.SetLegalMarkers(PlayScroll.LegalMarkersButton.IsChecked == true);

    private void BlunderAlerts_Click(object? sender, RoutedEventArgs e) => Model.SetBlunderAlerts(PlayScroll.BlunderAlertsButton.IsChecked == true);

    private async void BoardAids_Click(object? sender, RoutedEventArgs e)
    {
        if (!Model.IsPractice || _savingAppearance)
            return;

        AppearanceSettings updated = DeviceAppearance with
        {
            ShowAttackHeatmap = PlayScroll.AttackHeatmapToggle.IsChecked == true,
            ShowHangingPieces = PlayScroll.HangingPiecesToggle.IsChecked == true
        };
        _savingAppearance = true;
        PlayScroll.BoardAidsSaveError.IsVisible = false;
        PlayScroll.AttackHeatmapToggle.IsEnabled = PlayScroll.HangingPiecesToggle.IsEnabled = false;
        try
        {
            await Model.SaveAppearanceAsync(updated);
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.TraceError(error.ToString());
            PlayScroll.BoardAidsSaveError.IsVisible = Model.IsPractice;
        }
        finally
        {
            _savingAppearance = false;
            RefreshMatchCommands();
        }
    }

    private void PracticeAnalysis_Click(object? sender, RoutedEventArgs e)
        => Model.SetPracticeAnalysis(PlayScroll.PracticeAnalysisToggle.IsChecked == true);

    private void RefreshPracticeLines()
    {
        PlayScroll.PracticeAnalysisPanel.IsVisible = Model.PracticeAnalysisEnabled && !Model.IsFinished;
        IReadOnlyList<ComputerMoveCandidate> lines = Model.PracticeLines;
        PlayScroll.PracticeEvaluation.Text = lines.Count > 0 ? FormatEvaluation(lines[0])
            : Model.IsAnalyzingPractice ? Translate("EvaluatingPosition") : Translate("EvaluationUnavailable");
        if (!PlayScroll.PracticeAnalysisPanel.IsVisible)
            _selectedVariation = 0;

        if (ReferenceEquals(_shownPracticeLines, lines))
        {
            PaintVariationBoards();
            return;
        }

        _shownPracticeLines = lines;
        PlayScroll.PracticeVariations.Children.Clear();
        ClearVariationBoards();
        for (int index = 0; index < lines.Count; index++)
        {
            ComputerMoveCandidate candidate = lines[index];
            IReadOnlyList<(ChessMove Move, string Notation)> moves = Model.ReadPracticeLine(candidate);
            string evaluation = FormatEvaluation(candidate);
            string continuation = string.Join(' ', moves.Select(move => move.Notation));
            if (index < 2 && moves.Count > 0)
                AddVariationBoard(index, evaluation, moves);
            TextBlock line = new()
            {
                Text = $"{index + 1}. {evaluation}  ·  {continuation}",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13
            };
            AutomationProperties.SetAutomationId(line, $"practice-line-{index + 1}");
            PlayScroll.PracticeVariations.Children.Add(line);
        }

        LayoutVariationBoards();
        PaintVariationBoards();
    }

    private string FormatEvaluation(ComputerMoveCandidate candidate)
        => FormatEvaluation(candidate, Model.IsWhiteTurn);

    private static string FormatEvaluation(ComputerMoveCandidate candidate, bool whiteToMove)
    {
        bool favorsMover = (candidate.MateIn ?? candidate.Centipawns) >= 0;
        ChessColor favored = whiteToMove == favorsMover ? ChessColor.White : ChessColor.Black;
        return candidate.MateIn is int mate ? Translate("EngineScoreMate", SideName(favored), Math.Abs(mate))
            : candidate.Centipawns == 0 ? Translate("EngineScoreEven", 0.0)
            : Translate("EngineScoreAdvantage", ColorName(favored), Math.Abs(candidate.Centipawns) / 100.0);
    }

    private async void AssessDestinations_Click(object? sender, RoutedEventArgs e) => await Model.AssessDestinationsAsync();

    private void DeclineGuardMove_Click(object? sender, RoutedEventArgs e)
    {
        Model.DeclineGuardMove();
        if (Model.SelectedSquare is { } square)
            _squares[SlideSquareIndex(square[0], square[1])].Button.Focus();
    }

    private void TakeBack_Click(object? sender, RoutedEventArgs e) => Model.TakeBack();

    private void SwapSides_Click(object? sender, RoutedEventArgs e) => Model.SwapSides();

    private void OfferDraw_Click(object? sender, RoutedEventArgs e) => Model.RequestMatchDecision(MatchDecision.Draw);

    private void Resign_Click(object? sender, RoutedEventArgs e) => Model.RequestMatchDecision(MatchDecision.Resign);

    private void ConfirmMatchDecision_Click(object? sender, RoutedEventArgs e) => Model.ConfirmMatchDecision();
}
