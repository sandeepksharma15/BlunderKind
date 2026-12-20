using Avalonia.Controls;
using Avalonia.Interactivity;
using BlunderKind.Application;
using BlunderKind.Domain;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private sealed record SparringChoice(string Name, SparringPosition Position)
    {
        public override string ToString() => Name;
    }

    private bool _pendingSparring;
    private string? _reviewSparringPosition;
    private ChessPosition? _sparringStrengthStart;
    private string? _sparringOpponentId;

    private void RefreshSparringStrength()
    {
        PlayScroll.SparringStrengthPanel.IsVisible = Model.HasSparringStrength;
        PlayScroll.SparringOpponentPicker.IsEnabled = Model.CanChangeSparringOpponent;
        if (!PlayScroll.SparringStrengthPanel.IsVisible)
        {
            _sparringStrengthStart = null;
            return;
        }

        if (!ReferenceEquals(_sparringStrengthStart, Model.StartingPosition) || _sparringOpponentId != Model.Settings.OpponentId)
        {
            _sparringStrengthStart = Model.StartingPosition;
            _sparringOpponentId = Model.Settings.OpponentId;
            PlayScroll.SparringOpponentPicker.SelectedItem = StockfishOpponent.Find(_sparringOpponentId);
        }

        RefreshApplySparringOpponent();
    }

    private void RefreshApplySparringOpponent()
        => PlayScroll.ApplySparringOpponentButton.IsEnabled = Model.CanChangeSparringOpponent
            && PlayScroll.SparringOpponentPicker.SelectedItem is StockfishOpponent opponent
            && opponent.Id != _sparringOpponentId;

    private void ApplySparringOpponent_Click(object? sender, RoutedEventArgs e)
    {
        if (PlayScroll.SparringOpponentPicker.SelectedItem is StockfishOpponent opponent)
            Model.ChangeSparringOpponent(opponent.Id);
    }

    private void ShowSparringSetup()
    {
        AnalysisPage.SparringFen.Text = null;
        AnalysisPage.SparringStatus.Text = null;
        AnalysisPage.SparringPositionPicker.ItemsSource = SparringPosition.All
            .Select(position => new SparringChoice(Translate(position.NameKey), position)).ToArray();
        AnalysisPage.SparringPositionPicker.SelectedIndex = 0;
        AnalysisPage.SparringFen.Focus();
        AnalysisPage.SparringSetup.BringIntoView();
    }

    private void LoadSparringFen_Click(object? sender, RoutedEventArgs e)
        => LoadSparringPosition(AnalysisPage.SparringFen.Text ?? "");

    private void LoadSparringPreset_Click(object? sender, RoutedEventArgs e)
    {
        if (AnalysisPage.SparringPositionPicker.SelectedItem is SparringChoice selected)
            LoadSparringPosition(selected.Position.Fen);
    }

    private void LoadSparringPosition(string fen)
    {
        try
        {
            SetStudy(Model.OpenAnalysisFen(Model.ValidateCustomStart(fen.Trim())));
            ClearStudySelection();
            CloseStudyEditor();
            AnalysisPage.SparringStatus.Text = null;
            AnalysisPage.PlayStudyPositionButton.Focus();
            AnalysisPage.PlayStudyPositionButton.BringIntoView();
        }
        catch (FormatException error)
        {
            AnalysisPage.SparringStatus.Text = LessonText.Translate(error.Message);
        }
    }

    private void SparReviewPosition_Click(object? sender, RoutedEventArgs e)
    {
        if (_reviewGame is null || _reviewSparringPosition is not { } fen)
            return;

        try
        {
            string start = Model.ValidateCustomStart(fen);
            CloseReview();
            _pendingStartingFen = start;
            _pendingSparring = true;
            Model.RequestNewGame();
        }
        catch (FormatException error)
        {
            ReviewPage.SparReviewStatus.Text = LessonText.Translate(error.Message);
            ReviewPage.SparReviewStatus.IsVisible = true;
        }
    }
}
