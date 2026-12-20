using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using BlunderKind.Application;
using BlunderKind.Domain;
using static BlunderKind.UI.UiText;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private enum StartingPositionChoice { Standard, MaterialOdds, Opening, Chess960 }
    private enum GameModeChoice { Local, Computer, EngineMatch, Friend }

    private NewGameOptionsView GameOptions => DecisionOverlay.GameOptions;
    private StartingPositionChoice _startingPositionChoice;
    private GameModeChoice _gameModeChoice;
    private RadioButton[] _startChoices = [];
    private RadioButton[] _modeChoices = [];
    private bool _settingUpNewGame;
    private string? _pendingStartingFen;
    private (StockfishOpponent Opponent, LocalRatingPool Pool)? _recommendedStart;

    private static readonly (ChessTimeControl Control, string Label)[] _clockPresets =
    [
        (ChessTimeControl.Untimed, Translate("Untimed")), (ChessTimeControl.BlitzWithIncrement, "3+2"),
        (ChessTimeControl.Blitz, "5+3"), (ChessTimeControl.RapidWithIncrement, "10+5"),
        (ChessTimeControl.LongRapidWithIncrement, "15+10"),
        (ChessTimeControl.ClassicalTournament, Translate("ClassicalTournament")), (ChessTimeControl.Custom, Translate("Custom"))
    ];

    private void ConfigureNewGameControls()
    {
        _startChoices =
        [
            AddSetupTile(GameOptions.GameTypeChoices, "GameType", "standard", Translate("Standard"), () => SetStart(StartingPositionChoice.Standard)),
            AddSetupTile(GameOptions.GameTypeChoices, "GameType", "odds", Translate("MaterialOdds"), () => SetStart(StartingPositionChoice.MaterialOdds)),
            AddSetupTile(GameOptions.GameTypeChoices, "GameType", "opening", Translate("OpeningPosition"), () => SetStart(StartingPositionChoice.Opening)),
            AddSetupTile(GameOptions.GameTypeChoices, "GameType", "960", "Chess960", () => SetStart(StartingPositionChoice.Chess960))
        ];
        _modeChoices =
        [
            AddSetupTile(GameOptions.ModeChoices, "PlayMode", "board", Translate("NewGameOverTheBoard"), () => SetMode(GameModeChoice.Local)),
            AddSetupTile(GameOptions.ModeChoices, "PlayMode", "computer", Translate("NewGameAgainstComputer"), () => SetMode(GameModeChoice.Computer)),
            AddSetupTile(GameOptions.ModeChoices, "PlayMode", "match", Translate("ComputerVsComputer"), () => SetMode(GameModeChoice.EngineMatch)),
            AddSetupTile(GameOptions.ModeChoices, "PlayMode", "friend", Translate("NewGameFriend"), () => SetMode(GameModeChoice.Friend), available: false)
        ];

        GameOptions.OpeningPositionPicker.ItemsSource = OpeningPosition.All;
        GameOptions.OddsPiecePicker.ItemsSource = Enum.GetValues<OddsPiece>();
        GameOptions.OddsSidePicker.ItemsSource = Enum.GetValues<ChessColor>();
        GameOptions.OddsPiecePicker.ItemTemplate = new FuncDataTemplate<OddsPiece>((piece, _) =>
            new TextBlock { Text = Translate(piece.ToString()) });
        GameOptions.OddsSidePicker.ItemTemplate = new FuncDataTemplate<ChessColor>((color, _) =>
            new TextBlock { Text = ColorName(color) });
        GameOptions.OpeningPositionPicker.SelectionChanged += (_, _) => RefreshStartingPosition();
        GameOptions.OddsPiecePicker.SelectionChanged += (_, _) => RefreshStartingPosition();
        GameOptions.OddsSidePicker.SelectionChanged += (_, _) => RefreshStartingPosition();
        GameOptions.PracticeChoice.IsCheckedChanged += (_, _) => RefreshGameOptions();
        GameOptions.UnassistedChoice.IsCheckedChanged += (_, _) => RefreshGameOptions();
        GameOptions.RatedChoice.IsCheckedChanged += (_, _) => RefreshGameOptions();
        GameOptions.RatedTimeControlPicker.ItemsSource = _timeOptions.Where(option => LocalRating.PoolFor(option.Control) is not null).ToArray();
        GameOptions.RatedTimeControlPicker.SelectionChanged += (_, _) => RefreshGameOptions();
        GameOptions.PlayWhite.IsCheckedChanged += (_, _) => RefreshGameOptions();
        GameOptions.PlayBlack.IsCheckedChanged += (_, _) => RefreshGameOptions();
        GameOptions.PlayRandom.IsCheckedChanged += (_, _) => RefreshGameOptions();
        GameOptions.WhiteEnginePicker.SelectionChanged += (_, _) => RefreshGameOptions();
        GameOptions.BlackEnginePicker.SelectionChanged += (_, _) => RefreshGameOptions();
        ConfigureClockEditor();
        foreach ((ChessTimeControl control, string label) in _clockPresets)
        {
            Button preset = new() { Content = label, Tag = control, Margin = new Thickness(0, 0, 7, 6), Classes = { "tool" } };
            AutomationProperties.SetAutomationId(preset, $"time-preset-{control}");
            preset.Click += (_, _) =>
            {
                if (control == ChessTimeControl.Custom)
                    OpenClockEditor();
                else
                {
                    _newGameClock = _newGameClock with { TimeControl = control };
                    SelectRatedTimeControl(control);
                    RefreshGameOptions();
                }
            };
            GameOptions.TimePresets.Children.Add(preset);
        }

        ConfigureOpponentRoster();
        ConfigurePersonalityEditor();
    }

    private RadioButton AddSetupTile(Panel panel, string group, string icon, string name, Action selected, bool available = true)
    {
        StackPanel caption = new() { VerticalAlignment = VerticalAlignment.Center };
        caption.Children.Add(new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap });
        if (!available)
            caption.Children.Add(new TextBlock { Text = Translate("NewGameComingLater"), FontSize = 11, TextWrapping = TextWrapping.Wrap });

        Grid content = new() { ColumnDefinitions = new("37,*"), ColumnSpacing = 6 };
        content.Children.Add(new Image { Source = Artwork($"NewGame/{icon}.png"), Width = 37, Height = 37, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(caption, 1);
        content.Children.Add(caption);
        RadioButton tile = new()
        {
            GroupName = group,
            Content = content,
            IsEnabled = available,
            MinHeight = 60,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Classes = { "setup-choice" }
        };
        AutomationProperties.SetName(tile, name);
        AutomationProperties.SetAutomationId(tile, $"{(group == "GameType" ? "game-type" : "mode")}-{icon}");
        tile.IsCheckedChanged += (_, _) =>
        {
            if (tile.IsChecked == true)
                selected();
        };
        panel.Children.Add(tile);
        return tile;
    }

    private void SetStart(StartingPositionChoice start)
    {
        _startingPositionChoice = start;
        RefreshStartingPosition();
        RefreshGameOptions();
    }

    private void SetMode(GameModeChoice mode)
    {
        _gameModeChoice = mode;
        RefreshGameOptions();
        if (!_settingUpNewGame)
            _ = RefreshEloOptionsAsync();
    }

    private void PlayStudyPosition_Click(object? sender, RoutedEventArgs e)
    {
        if (_study is not { } study)
            return;

        try
        {
            string fen = Model.ValidateCustomStart(study.Current.Position.Fen);
            bool sparring = _homeDestination == "Play" && Model.Engines.Any(engine => engine.FromPosition is not null);
            CloseStudy();
            _pendingStartingFen = fen;
            _pendingSparring = sparring;
            Model.RequestNewGame();
        }
        catch (FormatException error)
        {
            AnalysisPage.StudyPlayError.Text = LessonText.Translate(error.Message);
            AnalysisPage.StudyPlayError.IsVisible = true;
        }
    }

    private void SetGameOptions()
    {
        _settingUpNewGame = true;
        try
        {
            bool useDefaultEngine = _recommendedStart is null && !_pendingSparring;
            GameSettings settings = _recommendedStart is { } recommended
                ? new(LocalRating.DefaultTimeControl(recommended.Pool), true, OpponentId: recommended.Opponent.Id, OpponentVersion: StockfishOpponent.CurrentVersion,
                    Rules: PlayRules.Rated, LegalMarkersEnabled: false)
                : Model.Settings;
            _recommendedStart = null;
            GameOptions.Chess960Index.Value = settings.Chess960Index ?? Random.Shared.Next(Chess960Start.PositionCount);
            GameOptions.OddsPiecePicker.SelectedItem = settings.Odds?.Piece ?? OddsPiece.Knight;
            GameOptions.OddsSidePicker.SelectedItem = settings.Odds?.GivingSide ?? ChessColor.Black;
            GameOptions.OpeningPositionPicker.SelectedItem = OpeningPosition.Find(settings.OpeningId) ?? OpeningPosition.All[0];
            StartingPositionChoice start = _pendingStartingFen is not null ? StartingPositionChoice.Standard
                : settings.Chess960Index is not null ? StartingPositionChoice.Chess960
                : settings.Odds is not null ? StartingPositionChoice.MaterialOdds
                : settings.OpeningId is not null ? StartingPositionChoice.Opening : StartingPositionChoice.Standard;
            _startChoices[(int)start].IsChecked = true;
            _startingPositionChoice = start;

            if (_pendingSparring && _pendingStartingFen?.Split(' ') is [_, var side, ..])
            {
                string? engineId = Model.Engines.FirstOrDefault(engine => engine.Id == ComputerEngine.StockfishId
                    && engine.FromPosition is not null)?.Id ?? Model.Engines.FirstOrDefault(engine => engine.FromPosition is not null)?.Id;
                settings = new(ChessTimeControl.Untimed, true, PlayerColor: side == "b" ? ChessColor.Black : ChessColor.White)
                {
                    ComputerEngineId = engineId
                };
            }

            if (useDefaultEngine && Model.Appearance?.DefaultEngineId is { } defaultId && Model.FindEngine(defaultId) is not null)
                settings = settings with { ComputerEngineId = defaultId };

            SetOpponentOptions(settings);
            GameModeChoice mode = settings.EngineMatch is not null ? GameModeChoice.EngineMatch
                : settings.ComputerOpponent ? GameModeChoice.Computer : GameModeChoice.Local;
            _modeChoices[(int)mode].IsChecked = true;
            _gameModeChoice = mode;
            SelectRatedTimeControl(LocalRating.PoolFor(settings.TimeControl) is not null ? settings.TimeControl : LocalRating.TimeControl);
            GameOptions.RatedChoice.IsChecked = settings.Rules == PlayRules.Rated && CanChooseRated;
            GameOptions.UnassistedChoice.IsChecked = settings.Rules != PlayRules.Practice && GameOptions.RatedChoice.IsChecked != true;
            GameOptions.PracticeChoice.IsChecked = GameOptions.UnassistedChoice.IsChecked != true && GameOptions.RatedChoice.IsChecked != true;
            (settings.PlayerColor == ChessColor.Black ? GameOptions.PlayBlack : GameOptions.PlayWhite).IsChecked = true;

            _newGameClock = new(settings.TimeControl, settings.CustomClock, settings.ComputerClock, settings.ComputerThinkSeconds);
            GameOptions.NewGameError.IsVisible = false;
        }
        finally
        {
            _settingUpNewGame = false;
        }

        RefreshStartingPosition();
        _ = LoadSetupRatingAsync();
        RefreshGameOptions();
        _ = RefreshEloOptionsAsync();
    }

    private StartingPositionChoice SelectedStart => _pendingStartingFen is null ? _startingPositionChoice : StartingPositionChoice.Standard;

    private void RandomizeChess960_Click(object? sender, RoutedEventArgs e)
        => GameOptions.Chess960Index.Value = Random.Shared.Next(Chess960Start.PositionCount);

    private MaterialOdds? ReadMaterialOdds() => SelectedStart == StartingPositionChoice.MaterialOdds
        && GameOptions.OddsPiecePicker.SelectedItem is OddsPiece piece && GameOptions.OddsSidePicker.SelectedItem is ChessColor side
        ? new(piece, side) : null;

    private void RefreshStartingPosition()
    {
        GameOptions.StartingPositionOptions.IsVisible = _pendingStartingFen is null;
        GameOptions.MaterialOddsOptions.IsVisible = SelectedStart == StartingPositionChoice.MaterialOdds;
        GameOptions.OpeningPositionOptions.IsVisible = SelectedStart == StartingPositionChoice.Opening;
        GameOptions.Chess960Options.IsVisible = SelectedStart == StartingPositionChoice.Chess960;
        OpeningStart? opening = GameOptions.OpeningPositionOptions.IsVisible && GameOptions.OpeningPositionPicker.SelectedItem is OpeningPosition selected
            ? Model.ReadOpeningStart(selected) : null;
        GameOptions.OpeningPositionHelp.Text = opening is null ? null
            : Translate("OpeningStartHint", opening.Notation, SideName(opening.Position.SideToMove));
        GameOptions.MaterialOddsHelp.Text = ReadMaterialOdds() is { } odds
            ? Translate("OddsStartHint", DescribeOdds(odds), odds.MissingSquare) : null;
    }

    private ComputerEngine? SelectedEngine => GameOptions.OpponentEnginePicker.SelectedItem as ComputerEngine;

    private bool UsesPersonalities => _gameModeChoice == GameModeChoice.Computer
        && SelectedEngine is { Id: ComputerEngine.StockfishId, FindCandidates: not null };

    private bool CanChooseRated => UsesPersonalities && _pendingStartingFen is null && SelectedStart == StartingPositionChoice.Standard
        && GameOptions.CustomEloChoice.IsChecked != true && LocalRating.ForOpponent(_selectedOpponent, RatedTimeControl) is not null;

    private ChessTimeControl RatedTimeControl => (GameOptions.RatedTimeControlPicker.SelectedItem as TimeOption)?.Control ?? LocalRating.TimeControl;

    private void SelectRatedTimeControl(ChessTimeControl control)
    {
        if (LocalRating.PoolFor(control) is not null)
            GameOptions.RatedTimeControlPicker.SelectedItem = _timeOptions.First(option => option.Control == control);
    }

    private PlayRules SelectedRules => GameOptions.RatedChoice.IsChecked == true && CanChooseRated ? PlayRules.Rated
        : GameOptions.UnassistedChoice.IsChecked == true || _gameModeChoice == GameModeChoice.EngineMatch ? PlayRules.Unassisted : PlayRules.Practice;

    private void RefreshGameOptions()
    {
        if (_settingUpNewGame)
            return;

        bool computer = _gameModeChoice == GameModeChoice.Computer;
        bool engineMatch = _gameModeChoice == GameModeChoice.EngineMatch;
        GameOptions.OpponentCard.IsVisible = computer || engineMatch;
        GameOptions.ComputerOptions.IsVisible = computer;
        GameOptions.OpponentOptions.IsVisible = UsesPersonalities;
        GameOptions.EngineStrengthHelp.IsVisible = computer && SelectedEngine is not null && !UsesPersonalities;
        GameOptions.EngineOptions.IsVisible = engineMatch && Model.Engines.Count > 0;
        GameOptions.ComputerUnavailable.IsVisible = (computer || engineMatch) && Model.Engines.Count == 0;
        GameOptions.EngineSettingsButton.IsVisible = GameOptions.ComputerUnavailable.IsVisible;
        GameOptions.ColorOptions.IsVisible = computer;
        GameOptions.PlayRulesOptions.IsVisible = !engineMatch;
        GameOptions.RatedChoice.IsEnabled = CanChooseRated;
        if (!CanChooseRated && GameOptions.RatedChoice.IsChecked == true)
            GameOptions.UnassistedChoice.IsChecked = true;

        GameOptions.PlayRulesHelp.Text = Translate(SelectedRules switch
        {
            PlayRules.Rated => "LocalRatedRulesHelp",
            PlayRules.Unassisted => "UnassistedHelp",
            _ => "PracticeHelp"
        });
        GameOptions.RatedAvailability.Text = Translate("LocalRatedAvailability");
        GameOptions.RatedAvailability.IsVisible = !CanChooseRated;
        GameOptions.TimePresets.IsVisible = SelectedRules != PlayRules.Rated;
        GameOptions.RatedTimeControlPicker.IsVisible = SelectedRules == PlayRules.Rated;

        RefreshOpponentPreview();
        RefreshRatingProjection();
        RefreshClockSummary();
        LayoutNewGame(Bounds.Width);
    }

    private ComputerColorChoice SelectedColor => GameOptions.PlayBlack.IsChecked == true ? ComputerColorChoice.Black
        : GameOptions.PlayRandom.IsChecked == true ? ComputerColorChoice.Random : ComputerColorChoice.White;

    private void RefreshClockSummary()
    {
        foreach (Button preset in GameOptions.TimePresets.Children.OfType<Button>())
            preset.Classes.Set("primary", preset.Tag is ChessTimeControl control && control == _newGameClock.TimeControl);

        NewGameClockChoice selectedClock = EffectiveNewGameClock();
        string clock = DescribeTimeControl(selectedClock);
        bool tournament = selectedClock.TimeControl == ChessTimeControl.ClassicalTournament;
        GameOptions.ClockHelp.IsVisible = tournament || SelectedRules != PlayRules.Rated;
        GameOptions.ClockHelp.Text = tournament ? Translate("ClassicalTournamentDetails") : clock;
        string color = SelectedColor == ComputerColorChoice.Random ? Translate("Random") : Translate(SelectedColor.ToString());
        string rules = Translate(SelectedRules == PlayRules.Rated ? "NewGameRated" : SelectedRules.ToString());
        GameOptions.SetupSummary.Text = string.Join(" · ", new[]
        {
            _pendingStartingFen is null ? AutomationProperties.GetName(_startChoices[(int)_startingPositionChoice]) : Translate("CustomPosition"),
            _gameModeChoice == GameModeChoice.Computer
                ? UsesPersonalities && GameOptions.CustomEloChoice.IsChecked != true ? _selectedOpponent.Name : SelectedEngine?.Name : null,
            _gameModeChoice == GameModeChoice.Computer ? color : null,
            clock,
            rules
        }.Where(value => !string.IsNullOrEmpty(value)));
    }

    private bool TryReadGameOptions([NotNullWhen(true)] out GameSettings? settings)
    {
        settings = null;
        GameOptions.NewGameError.IsVisible = false;
        if (_gameModeChoice == GameModeChoice.Friend)
            return false;

        MaterialOdds? odds = ReadMaterialOdds();
        OpeningPosition? opening = SelectedStart == StartingPositionChoice.Opening ? GameOptions.OpeningPositionPicker.SelectedItem as OpeningPosition : null;
        int? chess960Index = null;
        if (SelectedStart == StartingPositionChoice.MaterialOdds && odds is null)
            return RejectGame(Translate("ChooseAPieceAndTheSideGivingOdds"));
        if (SelectedStart == StartingPositionChoice.Opening && opening is null)
            return RejectGame(Translate("ChooseAnOpeningPosition"));
        if (SelectedStart == StartingPositionChoice.Chess960)
        {
            if (GameOptions.Chess960Index.Value is not decimal value || value < 0 || value >= Chess960Start.PositionCount
                || value != decimal.Truncate(value))
            {
                return RejectGame(Translate("EnterAChess960PositionNumberFrom0To959"));
            }

            chess960Index = (int)value;
        }

        string? fen = chess960Index is int number ? Chess960Start.CreateFen(number)
            : opening is not null ? Model.ReadOpeningStart(opening).Position.Fen : odds?.CreateStartingFen() ?? _pendingStartingFen;
        bool computer = _gameModeChoice == GameModeChoice.Computer;
        EngineMatchSettings? match = null;
        if (computer)
        {
            if (SelectedEngine is not { } engine)
                return RejectGame(Translate("NoChessEnginesAreAvailableInThisInstallation"));
            if (fen is not null && engine.FromPosition is null)
                return RejectGame(Translate("ThisEngineCannotPlayFromACustomPosition"));
        }
        else if (_gameModeChoice == GameModeChoice.EngineMatch)
        {
            if (GameOptions.WhiteEnginePicker.SelectedItem is not ComputerEngine white || GameOptions.BlackEnginePicker.SelectedItem is not ComputerEngine black)
                return RejectGame(Translate(Model.Engines.Count == 0 ? "NoChessEnginesAreAvailableInThisInstallation" : "ChooseAnEngineForWhiteAndBlack"));
            if (fen is not null && (white.FromPosition is null || black.FromPosition is null))
                return RejectGame(Translate("BothEnginesMustSupportCustomStartingPositions"));

            match = new(white.Id, black.Id);
        }

        NewGameClockChoice clock = EffectiveNewGameClock();
        StockfishEloSettings? elo = null;
        string? opponentId = null;
        if (UsesPersonalities)
        {
            if (GameOptions.CustomEloChoice.IsChecked == true)
            {
                if (GameOptions.EloPicker.SelectedItem is not int target || !GameOptions.EloPicker.IsEnabled)
                    return RejectGame(Translate("SelectAnAvailableEloTargetOrChooseAnotherOpponent"));

                elo = new(target);
            }
            else
                opponentId = _selectedOpponent.Id;
        }

        PlayRules rules = SelectedRules;
        settings = GameSettings.ForNewGame(clock.TimeControl, computer, SelectedColor, clock.CustomClock) with
        {
            StartingFen = fen,
            Chess960Index = chess960Index,
            Odds = odds,
            OpeningId = opening?.Id,
            ComputerEngineId = computer && SelectedEngine?.Id != ComputerEngine.StockfishId ? SelectedEngine?.Id : null,
            OpponentId = opponentId,
            CustomOpponent = opponentId is not null && _selectedOpponent.PortraitId is not null ? _selectedOpponent : null,
            StockfishElo = elo,
            OpponentVersion = opponentId is null ? 0 : StockfishOpponent.CurrentVersion,
            EngineMatch = match,
            ComputerClock = clock.ComputerClock,
            ComputerThinkSeconds = clock.ComputerThinkSeconds,
            Rules = rules,
            RatedMatch = rules == PlayRules.Rated ? LocalRating.ForOpponent(_selectedOpponent, clock.TimeControl) : null,
            LegalMarkersEnabled = rules == PlayRules.Practice
        };
        return true;
    }

    private void LayoutNewGame(double width)
    {
        if (width <= 32)
            return;

        bool wide = Model.IsNewGamePending && width >= 820;
        DecisionOverlay.DecisionPanel.MaxWidth = _personalityDraft is not null ? 540 : _editingClock ? 700
            : wide ? 1160 : Model.IsNewGamePending ? 680 : 380;
        DecisionOverlay.DecisionPanel.Width = Math.Min(width - 32, DecisionOverlay.DecisionPanel.MaxWidth);
        GameOptions.GameTypeChoices.Columns = GameOptions.ModeChoices.Columns = wide ? 4 : 2;
        GameOptions.NewGameLayout.ColumnDefinitions = [with(wide && GameOptions.OpponentCard.IsVisible ? "*,*" : "*")];
        GameOptions.NewGameLayout.RowDefinitions = [with(wide ? "Auto" : "Auto,Auto")];
        Grid.SetColumn(GameOptions.MatchCard, wide && GameOptions.OpponentCard.IsVisible ? 1 : 0);
        Grid.SetRow(GameOptions.MatchCard, wide ? 0 : 1);
        GameOptions.OpponentPortraitFrame.Width = GameOptions.OpponentPortraitFrame.Height = wide ? 146 : 96;
        GameOptions.OpponentResultsScroll.MaxHeight = wide ? 174 : 250;
        if (_editingClock)
            RefreshClockEditor();
    }

    private bool RejectGame(string message)
    {
        GameOptions.NewGameError.Text = message;
        GameOptions.NewGameError.IsVisible = true;
        DecisionOverlay.DecisionScroll.ScrollToEnd();
        return false;
    }

    private static string DescribeTimeControl(GameSettings settings)
        => DescribeTimeControl(new NewGameClockChoice(settings.TimeControl, settings.CustomClock, settings.ComputerClock, settings.ComputerThinkSeconds));

    private static string DescribeTimeControl(NewGameClockChoice settings)
    {
        string time = settings.TimeControl != ChessTimeControl.Custom || settings.CustomClock is not { } clock
            ? _timeOptions.FirstOrDefault(option => option.Control == settings.TimeControl)?.Label ?? Translate("TimeControl")
            : settings.ComputerClock is { } second
                ? Translate("NewGameClockPair", DescribeClock(clock), DescribeClock(second)) : DescribeClock(clock);
        return settings.ComputerThinkSeconds is int seconds ? Translate("NewGameClockWithLimit", time, seconds) : time;
    }

    private static string DescribeClock(CustomClockSettings clock)
    {
        string baseTime = $"{clock.InitialSeconds / 60}:{clock.InitialSeconds % 60:D2}";
        return clock.IncrementSeconds > 0 ? Translate("NewGameClockIncrement", baseTime, clock.IncrementSeconds)
            : clock.DelaySeconds > 0 ? Translate("NewGameClockDelay", baseTime, clock.DelaySeconds) : baseTime;
    }
}
