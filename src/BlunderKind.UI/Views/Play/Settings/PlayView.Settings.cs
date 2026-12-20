using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using BlunderKind.Application;
using BlunderKind.Domain;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private static readonly LastMoveIndicatorOption[] _lastMoveIndicatorOptions =
    [
        new(LastMoveIndicator.SquaresAndArrow, Translate("SquaresAndArrow")),
        new(LastMoveIndicator.Squares, Translate("ColoredSquares")),
        new(LastMoveIndicator.Arrow, Translate("Arrow")),
        new(LastMoveIndicator.Circles, Translate("FadedCircles"))
    ];

    private static readonly PieceInputOption[] _pieceInputOptions =
    [
        new(PieceInputMode.ClickAndDrag, Translate("ClickTapOrDrag")),
        new(PieceInputMode.ClickOrTap, Translate("ClickOrTapOnly")),
        new(PieceInputMode.DragOnly, Translate("DragOnly"))
    ];

    private static readonly char[] _appearancePreviewPieces = new ChessPosition(
        "r1bqkbnr/pppp1ppp/2n5/4p3/4P3/5N2/PPPP1PPP/RNBQKB1R w KQkq - 2 3", ChessColor.White, 2, "").ReadPieces();

    private readonly Dictionary<string, Bitmap> _artwork = [];
    private readonly Dictionary<string, IBrush> _tileBrushes = [];
    private ThemeCatalog? _themes;
    private BoardTheme? _boardTheme;
    private PieceTheme? _pieceTheme;
    private bool _savingAppearance;
    private CancellationTokenSource? _checkingEngines;
    private CancellationTokenSource? _downloadingEngine;
    private string? _downloadEngineId;
    private CancellationTokenSource? _addingEngine;

    private ThemeCatalog Themes => _themes ??= ThemeCatalog.Load();

    private void ConfigureSettings()
    {
        SettingsPage.EngineUpdateMessage.PropertyChanged += (_, args) =>
        {
            if (args.Property == TextBlock.TextProperty)
                SettingsPage.EngineUpdateMessage.IsVisible = !string.IsNullOrWhiteSpace(SettingsPage.EngineUpdateMessage.Text);
        };
        SettingsPage.BoardThemeChoice.ItemsSource = Themes.Boards;
        SettingsPage.PieceThemeChoice.ItemsSource = Themes.PieceSets;
        SettingsPage.LastMoveIndicatorChoice.ItemsSource = _lastMoveIndicatorOptions;
        SettingsPage.MuteGameplaySounds.IsVisible = Model.SupportsGameplaySounds;
        SettingsPage.PieceInputChoice.ItemsSource = _pieceInputOptions;
        SettingsPage.PieceInputChoice.SelectionChanged += (_, _) => AppearanceEdited();
        SettingsPage.AnimatePieceMoves.IsCheckedChanged += (_, _) => AppearanceEdited();
        SettingsPage.DefaultEngineChoice.SelectionChanged += (_, _) => UpdateDefaultEngineSave();
        SettingsPage.MuteGameplaySounds.IsCheckedChanged += (_, _) => AppearanceEdited();
        SettingsPage.LastMoveIndicatorChoice.SelectionChanged += (_, _) => AppearanceEdited();
        SettingsPage.BoardThemeChoice.SelectionChanged += (_, _) => RefreshThemePreview();
        SettingsPage.PieceThemeChoice.SelectionChanged += (_, _) => RefreshThemePreview();
    }

    private void RefreshEngineSettings()
    {
        if (Model.IsSettingsOpen)
            RefreshDefaultEngineChoices();

        string[] otherEngines = [.. Model.Engines
            .Where(engine => engine.Id is not (ComputerEngine.StockfishId or ComputerEngine.BerserkId or ComputerEngine.LeelaId))
            .Select(engine => engine.Name)];
        SettingsPage.EngineAvailability.IsVisible = otherEngines.Length > 0;
        SettingsPage.EngineAvailability.Text = Translate("EngineCatalogOtherEngines", string.Join(", ", otherEngines));
        bool busy = _checkingEngines is not null || _downloadingEngine is not null || _addingEngine is not null;
        RefreshEngineCard(ComputerEngine.StockfishId, "Stockfish", SettingsPage.DownloadStockfishButton, SettingsPage.StockfishStatus, busy);
        RefreshEngineCard(ComputerEngine.BerserkId, "Berserk", SettingsPage.DownloadBerserkButton, SettingsPage.BerserkStatus, busy);
        RefreshEngineCard(ComputerEngine.LeelaId, "Leela Chess Zero", SettingsPage.DownloadLeelaButton, SettingsPage.LeelaStatus, busy);
        SettingsPage.CheckEnginesButton.IsEnabled = !busy;
        SettingsPage.AddEngineButton.IsVisible = Model.CanAddEngine;
        SettingsPage.AddEngineButton.IsEnabled = !busy;
        SettingsPage.EngineExecutablePath.IsVisible = Model.CanAddEngine && OperatingSystem.IsLinux();
        SettingsPage.EngineExecutablePath.IsEnabled = !busy;
        SettingsPage.AddEngineButton.Content = SettingsPage.EngineExecutablePath.IsVisible ? Translate("AddUCIEngine") : Translate("BrowseForUciEngine");
        SettingsPage.EngineUpdateHelp.Text = OperatingSystem.IsAndroid()
            ? Translate("EngineCatalogAndroid")
            : Model.CanInstallEngine(ComputerEngine.StockfishId) || Model.CanInstallEngine(ComputerEngine.BerserkId)
                ? Translate("EngineCatalogWindows")
                : Model.CanAddEngine ? Translate("EngineInstallLocal") : Translate("EngineInstallHelp");
    }

    private void RefreshDefaultEngineChoices()
    {
        EngineChoice[] choices = [new(null, Translate("DefaultChessEngineAutomatic")), .. Model.Engines.Select(engine => new EngineChoice(engine.Id, engine.Name))];
        if (SettingsPage.DefaultEngineChoice.ItemsSource is EngineChoice[] current && current.SequenceEqual(choices))
            return;

        string? selected = SettingsPage.DefaultEngineChoice.SelectedItem is EngineChoice choice ? choice.Id : Model.Appearance?.DefaultEngineId;
        SettingsPage.DefaultEngineChoice.ItemsSource = choices;
        SettingsPage.DefaultEngineChoice.SelectedItem = choices.FirstOrDefault(item => item.Id == selected) ?? choices[0];
        UpdateDefaultEngineSave();
    }

    private void UpdateDefaultEngineSave()
    {
        SettingsPage.SaveDefaultEngineButton.IsEnabled = Model.IsSettingsOpen && !_savingAppearance
            && !_transferringBackup && SettingsPage.DefaultEngineChoice.SelectedItem is EngineChoice choice
            && choice.Id != Model.Appearance?.DefaultEngineId;
    }

    private sealed record EngineChoice(string? Id, string Name)
    {
        public override string ToString() => Name;
    }

    private void RefreshEngineCard(string id, string name, Button action, TextBlock status, bool busy)
    {
        bool available = Model.FindEngine(id) is not null;
        bool canInstall = Model.CanInstallEngine(id);
        bool downloading = _downloadEngineId == id;
        string state = available ? OperatingSystem.IsAndroid() ? "EngineCatalogBundled" : "EngineCatalogReady"
            : OperatingSystem.IsAndroid() && id != ComputerEngine.LeelaId ? "EngineCatalogNotBundled"
            : canInstall ? "EngineCatalogNotInstalled" : "EngineCatalogUnavailable";
        status.Text = Translate(state);
        action.IsVisible = canInstall;
        action.IsEnabled = !busy || downloading;
        string command = downloading ? "CancelDownload" : available ? "EngineCatalogGetLatest" : "EngineCatalogDownload";
        action.Content = Translate(command);
        AutomationProperties.SetName(action, downloading ? Translate(command) : $"{Translate(command)} · {name}");
    }

    private void ApplyAppearance()
    {
        BoardTheme board = Themes.Board(Model.Appearance);
        if (board != _boardTheme)
        {
            _boardTheme = board;
            IBrush light = TileBrush(board.Light);
            IBrush dark = TileBrush(board.Dark);
            for (int index = 0; index < _squares.Length; index++)
                _squares[index].Button.Background = (index / 8 + index % 8) % 2 == 0 ? light : dark;
        }

        PieceTheme pieces = Themes.Pieces(Model.Appearance);
        if (pieces != _pieceTheme)
        {
            _pieceTheme = pieces;
            Header.BrandPiece.Source = PieceImage('n');
        }
    }

    private void RefreshThemePreview()
    {
        if (SettingsPage.BoardThemeChoice.SelectedItem is not BoardTheme board || SettingsPage.PieceThemeChoice.SelectedItem is not PieceTheme pieces)
            return;

        PaintMiniBoard(SettingsPage.AppearancePreviewTiles, _appearancePreviewPieces, board, pieces);
        AppearanceEdited();
    }

    private void AppearanceEdited()
    {
        SettingsPage.AppearanceMessage.IsVisible = false;
        UpdateAppearanceSave();
    }

    private void UpdateAppearanceSave()
    {
        SettingsPage.SaveAppearanceButton.IsEnabled = Model.IsSettingsOpen && !_savingAppearance
            && SettingsPage.BoardThemeChoice.SelectedItem is BoardTheme board && SettingsPage.PieceThemeChoice.SelectedItem is PieceTheme pieces
            && SettingsPage.LastMoveIndicatorChoice.SelectedItem is LastMoveIndicatorOption indicator
            && SettingsPage.PieceInputChoice.SelectedItem is PieceInputOption input
            && (board != Themes.Board(Model.Appearance) || pieces != Themes.Pieces(Model.Appearance)
                || indicator.Value != CurrentLastMoveIndicator || input.Value != CurrentPieceInput
                || (SettingsPage.AnimatePieceMoves.IsChecked == true) != PieceSlidesEnabled
                || (SettingsPage.MuteGameplaySounds.IsChecked == true) != Model.GameplaySoundsMuted);
    }

    private LastMoveIndicator CurrentLastMoveIndicator
        => Model.Appearance?.LastMoveIndicator ?? LastMoveIndicator.SquaresAndArrow;

    private PieceInputMode CurrentPieceInput => Model.Appearance?.PieceInput ?? PieceInputMode.ClickAndDrag;

    private bool PieceSlidesEnabled => Model.Appearance?.AnimatePieceMoves == true;
    private AppearanceSettings DeviceAppearance => Model.Appearance ?? new(Themes.Defaults.Board, Themes.Defaults.PieceSet);

    private bool AttackHeatmapEnabled => Model.Appearance?.ShowAttackHeatmap == true;
    private bool HangingPiecesEnabled => Model.Appearance?.ShowHangingPieces == true;

    private Bitmap? PieceImage(char piece) => _pieceTheme is { } theme && piece != '\0' ? PieceImage(theme, piece) : null;

    private Bitmap PieceImage(PieceTheme theme, char piece)
        => Artwork(theme.Artwork(char.IsUpper(piece) ? "white" : "black", PieceKind(piece)));

    private IBrush TileBrush(string path)
    {
        if (!_tileBrushes.TryGetValue(path, out IBrush? brush))
        {
            brush = new ImageBrush { Source = Artwork(path), Stretch = Stretch.Fill };
            _tileBrushes.Add(path, brush);
        }

        return brush;
    }

    private Bitmap Artwork(string path)
    {
        if (!_artwork.TryGetValue(path, out Bitmap? bitmap))
        {
            using Stream stream = AssetLoader.Open(ThemeCatalog.ArtworkUri(path));
            bitmap = new Bitmap(stream);
            _artwork.Add(path, bitmap);
        }

        return bitmap;
    }

    private void Settings_Click(object? sender, RoutedEventArgs e)
    {
        Model.SetSettingsOpen(true);
        SettingsPage.CloseSettingsButton.Focus();
    }

    private void OpenEngineSettings_Click(object? sender, RoutedEventArgs e)
    {
        Model.Cancel();
        Settings_Click(sender, e);
        Dispatcher.UIThread.Post(() =>
        {
            if (Model.IsSettingsOpen)
                SettingsPage.EngineSettings.BringIntoView();
        }, DispatcherPriority.Background);
    }

    private void RefreshSettings()
    {
        RefreshEngineSettings();
        RefreshBackupSettings();
        if (SettingsPage.IsVisible == Model.IsSettingsOpen)
            return;

        SettingsPage.IsVisible = Model.IsSettingsOpen;
        if (Model.IsSettingsOpen)
        {
            LoadAppearanceSettings();
            SettingsPage.BackupStatus.Text = "";
            SettingsPage.Offset = default;
        }
        else
        {
            DiscardBackupSelection();
        }
    }

    private void LoadAppearanceSettings()
    {
        SettingsPage.BoardThemeChoice.SelectedItem = Themes.Board(Model.Appearance);
        SettingsPage.PieceThemeChoice.SelectedItem = Themes.Pieces(Model.Appearance);
        SettingsPage.LastMoveIndicatorChoice.SelectedItem = _lastMoveIndicatorOptions.First(option => option.Value == CurrentLastMoveIndicator);
        SettingsPage.MuteGameplaySounds.IsChecked = Model.GameplaySoundsMuted;
        SettingsPage.PieceInputChoice.SelectedItem = _pieceInputOptions.First(option => option.Value == CurrentPieceInput);
        SettingsPage.AnimatePieceMoves.IsChecked = PieceSlidesEnabled;
        if (SettingsPage.DefaultEngineChoice.ItemsSource is EngineChoice[] choices)
            SettingsPage.DefaultEngineChoice.SelectedItem = choices.FirstOrDefault(choice => choice.Id == Model.Appearance?.DefaultEngineId) ?? choices[0];

        UpdateDefaultEngineSave();
        SettingsPage.AppearanceMessage.IsVisible = false;
        UpdateAppearanceSave();
    }

    private void CloseSettings_Click(object? sender, RoutedEventArgs e) => CloseSettings();

    private async void SettingsHome_Click(object? sender, RoutedEventArgs e)
    {
        if (_savingAppearance || _transferringBackup)
            return;

        _homeDestination = null;
        _homeDestinationButton = null;
        HomePage.Offset = default;
        await Model.OpenHomeAsync();
        CloseSettings();
        FocusHomeAction();
    }

    private void CloseSettings()
    {
        if (_savingAppearance || _transferringBackup)
            return;

        _checkingEngines?.Cancel();
        _downloadingEngine?.Cancel();
        _addingEngine?.Cancel();
        Model.SetSettingsOpen(false);
        (Model.IsHome ? HomePage.HomeSettingsButton : Header.SettingsButton).Focus();
    }

    private async void SaveAppearance_Click(object? sender, RoutedEventArgs e)
    {
        if (!SettingsPage.SaveAppearanceButton.IsEnabled || SettingsPage.BoardThemeChoice.SelectedItem is not BoardTheme board
            || SettingsPage.PieceThemeChoice.SelectedItem is not PieceTheme pieces
            || SettingsPage.LastMoveIndicatorChoice.SelectedItem is not LastMoveIndicatorOption indicator
            || SettingsPage.PieceInputChoice.SelectedItem is not PieceInputOption input)
            return;

        await SaveSettingsAppearanceAsync(DeviceAppearance with
        {
            BoardId = board.Id,
            PieceSetId = pieces.Id,
            LastMoveIndicator = indicator.Value,
            GameplaySoundsMuted = SettingsPage.MuteGameplaySounds.IsChecked == true,
            PieceInput = input.Value,
            AnimatePieceMoves = SettingsPage.AnimatePieceMoves.IsChecked == true
        }, SettingsPage.AppearanceMessage);
    }

    private async void SaveDefaultEngine_Click(object? sender, RoutedEventArgs e)
    {
        if (!SettingsPage.SaveDefaultEngineButton.IsEnabled || SettingsPage.DefaultEngineChoice.SelectedItem is not EngineChoice choice)
            return;

        await SaveSettingsAppearanceAsync(DeviceAppearance with { DefaultEngineId = choice.Id }, SettingsPage.EngineUpdateMessage);
    }

    private async Task SaveSettingsAppearanceAsync(AppearanceSettings appearance, TextBlock message)
    {
        _savingAppearance = true;
        RefreshBackupSettings();
        SettingsPage.CloseSettingsButton.IsEnabled = SettingsPage.SettingsHomeButton.IsEnabled = SettingsPage.SaveAppearanceButton.IsEnabled = false;
        message.IsVisible = false;
        SetAppearanceControlsEnabled(false);
        try
        {
            await Model.SaveAppearanceAsync(appearance);
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.TraceError(error.ToString());
            message.Text = Translate("AppearanceSaveError");
            message.IsVisible = true;
        }
        finally
        {
            _savingAppearance = false;
            RefreshBackupSettings();
            SettingsPage.CloseSettingsButton.IsEnabled = SettingsPage.SettingsHomeButton.IsEnabled = true;
            SetAppearanceControlsEnabled(true);
            UpdateAppearanceSave();
        }
    }

    private void SetAppearanceControlsEnabled(bool enabled)
    {
        SettingsPage.BoardThemeChoice.IsEnabled = SettingsPage.PieceThemeChoice.IsEnabled = SettingsPage.LastMoveIndicatorChoice.IsEnabled = enabled;
        SettingsPage.PieceInputChoice.IsEnabled = SettingsPage.AnimatePieceMoves.IsEnabled = SettingsPage.MuteGameplaySounds.IsEnabled = enabled;
        SettingsPage.DefaultEngineChoice.IsEnabled = enabled;
        UpdateDefaultEngineSave();
    }

    private sealed record PieceInputOption(PieceInputMode Value, string Label)
    {
        public override string ToString() => Label;
    }

    private async void AddEngine_Click(object? sender, RoutedEventArgs e)
    {
        if (!SettingsPage.AddEngineButton.IsEnabled)
            return;

        using CancellationTokenSource registration = new();
        _addingEngine = registration;
        RefreshEngineSettings();
        try
        {
            string? path = SettingsPage.EngineExecutablePath.IsVisible ? SettingsPage.EngineExecutablePath.Text?.Trim() : null;
            if (SettingsPage.EngineExecutablePath.IsVisible)
            {
                if (string.IsNullOrEmpty(path) || !Path.IsPathFullyQualified(path))
                {
                    SettingsPage.EngineUpdateMessage.Text = Translate("EngineFullPathRequired");
                    return;
                }
            }
            else
            {
                if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
                    return;

                IReadOnlyList<IStorageFile> files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = Translate("EnginePickerTitle"),
                    FileTypeFilter = OperatingSystem.IsWindows()
                        ? [new FilePickerFileType(Translate("EnginePickerWindows")) { Patterns = ["*.exe"] }]
                        : [FilePickerFileTypes.All]
                });
                path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
            }

            if (path is null || registration.IsCancellationRequested)
                return;

            SettingsPage.EngineUpdateMessage.Text = Translate("EngineCheckingUci");
            ComputerEngine engine = await Model.AddEngineAsync(path, registration.Token);
            SettingsPage.EngineExecutablePath.Text = null;
            SettingsPage.EngineUpdateMessage.Text = Translate("EngineReady", engine.Name);
        }
        catch (OperationCanceledException) when (registration.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.TraceError(error.ToString());
            SettingsPage.EngineUpdateMessage.Text = Translate("EngineStartFailed");
        }
        finally
        {
            _addingEngine = null;
            RefreshEngineSettings();
        }
    }

    private async Task DownloadEngineAsync(string id, string name)
    {
        if (_downloadingEngine is { } activeDownload)
        {
            if (_downloadEngineId == id)
                activeDownload.Cancel();

            return;
        }

        if (!Model.CanInstallEngine(id) || _checkingEngines is not null || _addingEngine is not null)
            return;

        using CancellationTokenSource download = new();
        _downloadingEngine = download;
        _downloadEngineId = id;
        SettingsPage.EngineDownloadProgress.Value = 0;
        SettingsPage.EngineDownloadProgress.IsVisible = true;
        Progress<int> progress = new(percent =>
        {
            if (_downloadingEngine == download)
                SettingsPage.EngineDownloadProgress.Value = percent;
        });
        RefreshEngineSettings();
        SettingsPage.EngineUpdateMessage.Text = Translate("EngineCatalogDownloading", name);
        try
        {
            await Model.InstallEngineAsync(id, progress, download.Token);
            SettingsPage.EngineUpdateMessage.Text = Translate("EngineReady", name);
        }
        catch (OperationCanceledException) when (download.IsCancellationRequested)
        {
            SettingsPage.EngineUpdateMessage.Text = Translate("EngineCatalogCancelled", name);
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.TraceError(error.ToString());
            SettingsPage.EngineUpdateMessage.Text = Translate("EngineCatalogInstallFailed", name);
        }
        finally
        {
            _downloadingEngine = null;
            _downloadEngineId = null;
            SettingsPage.EngineDownloadProgress.IsVisible = false;
            RefreshEngineSettings();
        }
    }

    private sealed record LastMoveIndicatorOption(LastMoveIndicator Value, string Label)
    {
        public override string ToString() => Label;
    }

    private async void CheckEngines_Click(object? sender, RoutedEventArgs e)
    {
        if (_checkingEngines is not null || _downloadingEngine is not null)
            return;

        using CancellationTokenSource check = new();
        _checkingEngines = check;
        RefreshEngineSettings();
        SettingsPage.EngineUpdateMessage.Text = Translate("EngineCheckingReleases");
        try
        {
            List<Task<string>> checks =
            [
                EngineRelease.Stockfish.CheckAsync(Model.FindEngine(ComputerEngine.StockfishId), check.Token),
                EngineRelease.Berserk.CheckAsync(Model.FindEngine(ComputerEngine.BerserkId), check.Token)
            ];
            if (Model.CanInstallEngine(ComputerEngine.LeelaId))
                checks.Add(EngineRelease.Leela.CheckAsync(Model.FindEngine(ComputerEngine.LeelaId), check.Token));

            string[] results = await Task.WhenAll(checks);
            SettingsPage.EngineUpdateMessage.Text = string.Join(Environment.NewLine, results);
        }
        catch (OperationCanceledException) when (check.IsCancellationRequested)
        {
            SettingsPage.EngineUpdateMessage.Text = string.Empty;
        }
        finally
        {
            _checkingEngines = null;
            RefreshEngineSettings();
        }
    }
}