using System.Diagnostics;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using BlunderKind.Application;
using BlunderKind.Domain;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    #region Fields

    private CancellationTokenSource? _loadingStudyLibrary;
    private AnalysisStudyEntry? _savedStudy;
    private bool _savingStudy;

    #endregion

    #region Methods

    private void SetStudy(AnalysisStudy study, AnalysisStudyEntry? entry = null)
    {
        _study = study;
        _studyProfile = Model.Profile?.Id;
        _savedStudy = entry;
        AnalysisPage.StudyName.Text = entry?.Name;
        AnalysisPage.StudyCollection.SelectedIndex = entry?.RepertoireSide switch
        {
            ChessColor.White => 1,
            ChessColor.Black => 2,
            _ => 0
        };
        AnalysisPage.StudySaveStatus.Text = null;
        AnalysisPage.StudyText.Text = null;
        AnalysisPage.StudyTransferStatus.Text = null;
        ShowKeptLineStatus(null);
    }

    private void NewStudy_Click(object? sender, RoutedEventArgs e)
    {
        SetStudy(Model.OpenAnalysisFen());
        OpenStudy();
    }

    private void NewRepertoireStudy_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string side })
            return;

        SetStudy(Model.OpenAnalysisFen());
        AnalysisPage.StudyCollection.SelectedIndex = side == "White" ? 1 : 2;
        AnalysisPage.StudyOpeningExplorer.IsExpanded = true;
        OpenStudy();
    }

    private async Task LoadStudyLibraryAsync()
    {
        if (Model.Profile is not { } profile)
            return;

        _loadingStudyLibrary?.Cancel();
        using CancellationTokenSource loading = new();
        _loadingStudyLibrary = loading;
        HomeDestinationPage.StudyLibraryEntries.Children.Clear();
        HomeDestinationPage.WhiteRepertoireEntries.Children.Clear();
        HomeDestinationPage.BlackRepertoireEntries.Children.Clear();
        HomeDestinationPage.StudyLibraryStatus.Text = Translate("LoadingStudies");
        try
        {
            GameLibraryFilter? filter = _gameLibraryFilter;
            IReadOnlyList<GameLibraryStudy> entries = await Model.ReadGameLibraryStudiesAsync(profile.Id, loading.Token);
            if (loading.IsCancellationRequested || Model.Profile?.Id != profile.Id)
                return;

            HomeDestinationPage.StudyLibraryStatus.Text = null;
            for (int index = 0; index < entries.Count; index++)
            {
                GameLibraryStudy item = entries[index];
                AnalysisStudyEntry entry = item.Study;
                if (entry.RepertoireSide is null && filter?.Matches(item.Metadata) == false)
                    continue;
                Button button = new() { Content = new TextBlock { Text = entry.Name, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    Tag = entry, Classes = { "tool" } };
                AutomationProperties.SetAutomationId(button, $"study-library-entry-{index + 1}");
                AutomationProperties.SetName(button, entry.Name);
                button.Click += OpenSavedStudy_Click;
                StackPanel collection = entry.RepertoireSide switch
                {
                    ChessColor.White => HomeDestinationPage.WhiteRepertoireEntries,
                    ChessColor.Black => HomeDestinationPage.BlackRepertoireEntries,
                    _ => HomeDestinationPage.StudyLibraryEntries
                };
                collection.Children.Add(button);
            }

            if (HomeDestinationPage.StudyLibraryEntries.Children.Count == 0)
                HomeDestinationPage.StudyLibraryStatus.Text = Translate(filter is null ? "SavedStudiesHere" : "LibraryNoStudiesMatch");
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (!loading.IsCancellationRequested)
                HomeDestinationPage.StudyLibraryStatus.Text = Translate("StudyLibraryLoadFailed");
        }
        finally
        {
            if (_loadingStudyLibrary == loading)
                _loadingStudyLibrary = null;
        }
    }

    private async void OpenSavedStudy_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: AnalysisStudyEntry entry } || Model.Profile is not { } profile)
            return;

        try
        {
            string? pgn = await Model.ReadAnalysisStudyAsync(profile.Id, entry.Id);
            if (_homeDestination != "Analyze" || _studyOpen || Model.Profile?.Id != profile.Id)
                return;

            if (pgn is null)
            {
                HomeDestinationPage.StudyLibraryStatus.Text = Translate("StudyUnavailable");
                return;
            }

            SetStudy(Model.OpenAnalysisPgn(pgn), entry);
            OpenStudy();
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (_homeDestination == "Analyze" && !_studyOpen && Model.Profile?.Id == profile.Id)
                HomeDestinationPage.StudyLibraryStatus.Text = Translate("StudyOpenFailed");
        }
    }

    private async void SaveStudy_Click(object? sender, RoutedEventArgs e)
    {
        string name = (AnalysisPage.StudyName.Text ?? "").Trim();
        if (name.Length == 0 || name.Any(char.IsControl))
        {
            AnalysisPage.StudySaveStatus.Text = Translate("StudyNameRequired");
            return;
        }

        ChessColor? side = AnalysisPage.StudyCollection.SelectedIndex switch
        {
            1 => ChessColor.White,
            2 => ChessColor.Black,
            _ => null
        };
        if (side is ChessColor color && _study is { } study && !study.HasOpeningLineFor(color))
        {
            AnalysisPage.StudySaveStatus.Text = study.Root.Position.Fen == AnalysisStudy.InitialFen
                ? Translate("RepertoireMoveRequired", SideName(color))
                : Translate("RepertoireStandardStartRequired");
            return;
        }

        AnalysisStudyEntry entry = new(_savedStudy?.Id ?? Guid.NewGuid(), name) { RepertoireSide = side };
        if (await SaveCurrentStudyAsync(entry))
            AnalysisPage.StudySaveStatus.Text = side is null ? Translate("StudySaved") : Translate("SavedToRepertoire", SideName(side.Value));
    }

    private async void KeepStudyLine_Click(object? sender, RoutedEventArgs e)
    {
        if (_savingStudy || _studyLine is not { } line || _study is not { } study
            || !study.AddPreviewLine(line.Positions))
            return;

        _studyLine = null;
        PaintStudy();
        if (_savedStudy is not { } entry)
        {
            ShowKeptLineStatus(Translate("StudyLineAdded"));
            return;
        }

        ShowKeptLineStatus(Translate("SavingStudyLine"));
        bool saved = await SaveCurrentStudyAsync(entry);
        if (_study == study && _studyOpen)
            ShowKeptLineStatus(saved ? Translate("StudyLineAddedAndSaved") : Translate("StudyLineSaveRetry"));
    }

    private async Task<bool> SaveCurrentStudyAsync(AnalysisStudyEntry entry)
    {
        if (_savingStudy || _study is not { } study || _studyProfile is not { } profile)
            return false;

        _savingStudy = true;
        AnalysisPage.SaveStudyButton.IsEnabled = AnalysisPage.KeepStudyLineButton.IsEnabled = AnalysisPage.ApplyStudyAnnotationButton.IsEnabled = false;
        AnalysisPage.StudySaveStatus.Text = null;
        try
        {
            await Model.SaveAnalysisStudyAsync(profile, entry, study.ToPgn());
            if (_study != study)
                return false;

            _savedStudy = entry;
            return true;
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (_study == study)
                AnalysisPage.StudySaveStatus.Text = Translate("StudySaveFailed");
            return false;
        }
        finally
        {
            _savingStudy = false;
            AnalysisPage.SaveStudyButton.IsEnabled = AnalysisPage.KeepStudyLineButton.IsEnabled = AnalysisPage.ApplyStudyAnnotationButton.IsEnabled = true;
        }
    }

    private void ShowKeptLineStatus(string? message)
    {
        AnalysisPage.StudyKeepStatus.Text = message;
        AnalysisPage.StudyKeepStatus.IsVisible = message is not null;
    }

    #endregion
}
