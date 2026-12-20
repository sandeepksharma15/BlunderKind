using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using BlunderKind.Application;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private CancellationTokenSource? _loadingReviewNotes;
    private Dictionary<int, string>? _reviewNotes;
    private readonly Dictionary<int, string> _reviewNoteDrafts = [];
    private Task<bool> _pendingReviewNote = Task.FromResult(true);
    private int _reviewNotePly;

    private void ReflectFirst_Click(object? sender, RoutedEventArgs e)
    {
        if (ReviewPage.ReflectFirstCheckBox.IsChecked == true && _reviewGame is { } game)
        {
            _ = SaveCurrentReviewNoteAsync();
            ShowReflection(game);
        }
        else if (_finishedReview is { Version: 1, Mistakes.Length: 0 })
        {
            ReviewPage.ReviewStatus.Text = Translate("ReviewEngineReady");
        }
    }

    private void ShowReflection(ChessGameSave game, int? ply = null)
    {
        _reviewRun++;
        Model.CancelGameReview();
        int selectedPly = ply ?? (_selectedTimelineMove?.Tag as int?) ?? 1;
        ResetReviewPractice();
        _reviewMistakes = [];
        _reviewIndex = -1;
        ReviewPage.ReviewProgress.IsVisible = false;
        ReviewPage.FindBetterMovesButton.IsVisible = false;
        ReviewPage.ReviewSearchOptions.IsVisible = Model.HasReviewEngine;
        try
        {
            _finishedReview = Model.ReflectOnGame(game);
            ReviewPage.ReviewStatus.Text = Translate("ReviewReflectStatus");
            BuildReviewTimeline(_finishedReview);
            ReviewPage.ReviewLayout.IsVisible = true;
            ShowTimelinePly(selectedPly);
        }
        catch (InvalidDataException error)
        {
            Debug.WriteLine(error);
            ReviewPage.ReviewLayout.IsVisible = false;
            ReviewPage.ReviewStatus.Text = Translate("ReviewCouldNotFinish");
        }

        RefreshReviewSearchButton();
    }

    private void ResetReviewReflection()
    {
        _loadingReviewNotes?.Cancel();
        _loadingReviewNotes = null;
        _reviewNotes = null;
        _reviewNoteDrafts.Clear();
        _reviewNotePly = 0;
        _selectedTimelineMove = null;
        ReviewPage.ReflectionActions.IsVisible = ReviewPage.ReviewNotesPanel.IsVisible = ReviewPage.ReviewExportStatus.IsVisible = false;
        ReviewPage.ExportReviewPgnButton.IsEnabled = false;
        SizeReview(Bounds.Width);
    }

    private async Task LoadReviewNotesAsync(ChessGameSave game)
    {
        if (Model.Profile is not { } profile)
            return;

        using CancellationTokenSource loading = new();
        _loadingReviewNotes = loading;
        try
        {
            await _pendingReviewNote;
            IReadOnlyDictionary<int, string> notes = await Model.ReadReviewNotesAsync(profile.Id, game.Id, loading.Token);
            if (loading.IsCancellationRequested || Model.Profile?.Id != profile.Id)
                return;

            _reviewNotes = new(notes);
            ReviewPage.ExportReviewPgnButton.IsEnabled = true;
            if (_selectedTimelineMove?.Tag is int ply)
                ShowReviewNote(ply);
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            if (!loading.IsCancellationRequested)
            {
                ReviewPage.ReviewExportStatus.IsVisible = true;
                ReviewPage.ReviewExportStatus.Text = Translate("ReviewNotesLoadFailed");
            }
        }
        finally
        {
            if (_loadingReviewNotes == loading)
                _loadingReviewNotes = null;
        }
    }

    private void ShowReviewNote(int ply)
    {
        if (_reviewNotes is not { } notes || _reviewGame is null)
            return;

        if (_reviewNotePly != ply)
        {
            _reviewNotePly = ply;
            ReviewPage.ReviewNoteEditor.Text = _reviewNoteDrafts.GetValueOrDefault(ply) ?? notes.GetValueOrDefault(ply);
            ReviewPage.ReviewNoteStatus.IsVisible = false;
        }

        if (!ReviewPage.ReviewNotesPanel.IsVisible)
        {
            ReviewPage.ReviewNotesPanel.IsVisible = true;
            SizeReview(Bounds.Width);
        }
    }

    private Task<bool> SaveCurrentReviewNoteAsync(bool showStatus = false)
    {
        if (_reviewNotes is not { } notes || _reviewGame is not { } game || Model.Profile is not { } profile || _reviewNotePly <= 0)
            return _pendingReviewNote;

        int ply = _reviewNotePly;
        string note = (ReviewPage.ReviewNoteEditor.Text ?? "").Trim();
        _reviewNoteDrafts[ply] = note;
        return _pendingReviewNote = PersistReviewNoteAsync(_pendingReviewNote, notes, profile.Id, game.Id, ply, note, showStatus);
    }

    private async Task<bool> PersistReviewNoteAsync(Task<bool> previous, Dictionary<int, string> notes,
        Guid profileId, Guid gameId, int ply, string note, bool showStatus)
    {
        await previous;
        bool saved = true;
        try
        {
            if (note != (notes.GetValueOrDefault(ply) ?? ""))
            {
                saved = await Model.SaveReviewNoteAsync(profileId, gameId, ply, note);
                if (saved && note.Length == 0)
                    notes.Remove(ply);
                else if (saved)
                    notes[ply] = note;
            }
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            saved = false;
        }

        if (ReferenceEquals(_reviewNotes, notes) && _reviewNotePly == ply && (showStatus || !saved))
        {
            ReviewPage.ReviewNoteStatus.Text = Translate(saved ? "ReviewNoteSaved" : "ReviewNoteSaveFailed");
            ReviewPage.ReviewNoteStatus.IsVisible = true;
        }

        return saved;
    }

    private async void ExportReviewPgn_Click(object? sender, RoutedEventArgs e)
    {
        if (_reviewGame is not { } game || _reviewNotes is not { } notes || Model.Profile is not { } profile)
            return;

        ReviewPage.ReviewExportStatus.IsVisible = true;
        ReviewPage.ReviewExportStatus.Text = null;
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanSave: true } storage)
        {
            ReviewPage.ReviewExportStatus.Text = Translate("NotationFileSavingUnavailable");
            return;
        }

        ReviewPage.ExportReviewPgnButton.IsEnabled = false;
        try
        {
            await SaveCurrentReviewNoteAsync();
            if (!ReferenceEquals(notes, _reviewNotes))
                return;
            foreach ((int ply, string note) in _reviewNoteDrafts.ToArray())
            {
                Task<bool> saved = _pendingReviewNote = PersistReviewNoteAsync(_pendingReviewNote,
                    notes, profile.Id, game.Id, ply, note, showStatus: false);
                if (!await saved)
                {
                    if (ReferenceEquals(notes, _reviewNotes))
                        ReviewPage.ReviewExportStatus.Text = Translate("ReviewNoteSaveFailed");
                    return;
                }
            }

            if (!ReferenceEquals(notes, _reviewNotes))
                return;

            string pgn = Model.ExportReviewedGame(game, notes);
            using IStorageFile? file = await storage.SaveFilePickerAsync(new()
            {
                Title = Translate("SaveChessNotation"),
                SuggestedFileName = "blunderkind-game",
                DefaultExtension = "pgn",
                FileTypeChoices = [new(Translate("PgnStudy")) { Patterns = ["*.pgn"], MimeTypes = ["application/x-chess-pgn"] }]
            });
            if (file is null)
                return;

            await using (Stream stream = await file.OpenWriteAsync())
            await using (StreamWriter writer = new(stream))
                await writer.WriteAsync(pgn);

            if (ReferenceEquals(notes, _reviewNotes))
                ReviewPage.ReviewExportStatus.Text = Translate("NotationFileSaved", file.Name);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
        {
            Debug.WriteLine(error);
            if (ReferenceEquals(notes, _reviewNotes))
                ReviewPage.ReviewExportStatus.Text = Translate("NotationFileSaveFailed");
        }
        finally
        {
            if (ReferenceEquals(notes, _reviewNotes))
                ReviewPage.ExportReviewPgnButton.IsEnabled = true;
        }
    }
}
