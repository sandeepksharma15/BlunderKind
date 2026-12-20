using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using BlunderKind.Application;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private GameLibraryFilter? _gameLibraryFilter;
    private CancellationTokenSource? _importingLibraryPgn;

    private async void ApplyLibraryFilters_Click(object? sender, RoutedEventArgs e)
    {
        DateOnly? from = HomeDestinationPage.LibraryFromDate.SelectedDate is { } first ? DateOnly.FromDateTime(first.Date) : null;
        DateOnly? to = HomeDestinationPage.LibraryToDate.SelectedDate is { } last ? DateOnly.FromDateTime(last.Date) : null;
        if (from > to)
        {
            HomeDestinationPage.LibraryFilterStatus.Text = Translate("LibraryInvalidDateRange");
            HomeDestinationPage.LibraryFilterStatus.IsVisible = true;
            return;
        }

        GameLibraryResult? result = HomeDestinationPage.LibraryResultPicker.SelectedIndex switch
        {
            1 => GameLibraryResult.WhiteWon,
            2 => GameLibraryResult.BlackWon,
            3 => GameLibraryResult.Draw,
            4 => GameLibraryResult.Unknown,
            _ => null
        };
        bool? reviewed = HomeDestinationPage.LibraryAnalysisPicker.SelectedIndex switch
        {
            1 => true,
            2 => false,
            _ => null
        };
        string query = HomeDestinationPage.LibrarySearchQuery.Text?.Trim() ?? "";
        _gameLibraryFilter = query.Length > 0 || from is not null || to is not null || result is not null || reviewed is not null
            ? new(query, from, to, result, reviewed) : null;
        HomeDestinationPage.LibraryFilterStatus.IsVisible = false;
        await Task.WhenAll(LoadReviewLibraryAsync(), LoadStudyLibraryAsync());
    }

    private void ClearLibraryFilters_Click(object? sender, RoutedEventArgs e)
    {
        HomeDestinationPage.LibrarySearchQuery.Text = null;
        HomeDestinationPage.LibraryFromDate.SelectedDate = null;
        HomeDestinationPage.LibraryToDate.SelectedDate = null;
        HomeDestinationPage.LibraryResultPicker.SelectedIndex = HomeDestinationPage.LibraryAnalysisPicker.SelectedIndex = 0;
        ApplyLibraryFilters_Click(sender, e);
    }

    private async void ImportLibraryPgn_Click(object? sender, RoutedEventArgs e)
    {
        if (_importingLibraryPgn is not null || Model.Profile is not { } profile)
            return;

        TextBlock status = HomeDestinationPage.LibraryImportStatus;
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
        {
            status.IsVisible = true;
            status.Text = Translate("NotationFileBrowsingUnavailable");
            return;
        }

        using CancellationTokenSource import = new();
        _importingLibraryPgn = import;
        HomeDestinationPage.ImportLibraryPgnButton.IsEnabled = false;
        status.IsVisible = false;
        try
        {
            IReadOnlyList<IStorageFile> files = await storage.OpenFilePickerAsync(new()
            {
                Title = Translate("LibraryImportPgn"),
                FileTypeFilter = [new(Translate("PgnStudy")) { Patterns = ["*.pgn"], MimeTypes = ["application/x-chess-pgn"] }]
            });
            using IStorageFile? file = files.FirstOrDefault();
            if (file is null || import.IsCancellationRequested || Model.Profile?.Id != profile.Id)
                return;

            status.Text = Translate("LibraryImportingPgn");
            status.IsVisible = true;
            await using Stream stream = await file.OpenReadAsync();
            using StreamReader reader = new(stream);
            char[] buffer = new char[AnalysisStudy.MaximumPgnCollectionLength + 1];
            int length = await reader.ReadBlockAsync(buffer.AsMemory(), import.Token);
            if (length == buffer.Length)
            {
                status.Text = Translate("LibraryPgnSizeLimit");
                return;
            }

            int count = await Model.ImportPgnLibraryAsync(profile.Id, new string(buffer, 0, length), Translate("LibraryPgnGame"), import.Token);
            if (_homeDestination == "Analyze" && Model.Profile?.Id == profile.Id)
            {
                status.Text = Translate(count == 1 ? "LibraryImportedOneGame" : "LibraryImportedGames", count);
                await LoadStudyLibraryAsync();
            }
        }
        catch (OperationCanceledException) when (import.IsCancellationRequested)
        {
        }
        catch (IllegalPgnMoveException error)
        {
            status.Text = Translate("IllegalPgnMove", error.Notation, error.MoveNumber);
        }
        catch (FormatException error)
        {
            status.Text = Translate("LibraryPgnInvalid", LessonText.Translate(error.Message));
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
            status.Text = Translate("LibraryPgnImportFailed");
        }
        finally
        {
            _importingLibraryPgn = null;
            HomeDestinationPage.ImportLibraryPgnButton.IsEnabled = true;
        }
    }
}
