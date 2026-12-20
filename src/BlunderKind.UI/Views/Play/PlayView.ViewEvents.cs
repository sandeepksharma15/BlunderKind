using BlunderKind.Application;

namespace BlunderKind.UI;

public sealed partial class PlayView
{
    private void ConnectFeatureViews()
    {
        DecisionOverlay.GameOptions.RandomizeChess960Button.Click += RandomizeChess960_Click;


        DecisionOverlay.GameOptions.EngineSettingsButton.Click += OpenEngineSettings_Click;

        DecisionOverlay.ProfileOptions.AvatarChoice.SelectionChanged += AvatarChoice_Changed;
        DecisionOverlay.ProfileOptions.ImportAvatarButton.Click += ImportAvatar_Click;
        DecisionOverlay.ProfileOptions.AvatarZoom.ValueChanged += AvatarCrop_Changed;
        DecisionOverlay.ProfileOptions.AvatarHorizontal.ValueChanged += AvatarCrop_Changed;
        DecisionOverlay.ProfileOptions.AvatarVertical.ValueChanged += AvatarCrop_Changed;
        DecisionOverlay.ProfileOptions.SaveAvatarButton.Click += SaveAvatar_Click;
        DecisionOverlay.ProfileOptions.CreateProfileButton.Click += CreateProfile_Click;

        Header.NewGameButton.Click += NewGame_Click;
        Header.SettingsButton.Click += ReturnHome_Click;

        PlayScroll.ReviewCompletedButton.Click += ReviewCompleted_Click;
        PlayScroll.FlipButton.Click += Flip_Click;
        PlayScroll.TakeBackButton.Click += TakeBack_Click;
        PlayScroll.SwapSidesButton.Click += SwapSides_Click;
        PlayScroll.DeclineGuardMoveButton.Click += DeclineGuardMove_Click;
        PlayScroll.AcceptGuardMoveButton.Click += (_, _) => Model.AcceptGuardMove();
        PlayScroll.BlunderGuardToggle.Click += (_, _) => Model.SetBlunderGuard(PlayScroll.BlunderGuardToggle.IsChecked == true);
        PlayScroll.SparringOpponentPicker.ItemsSource = StockfishOpponent.All;
        PlayScroll.SparringOpponentPicker.SelectionChanged += (_, _) => RefreshApplySparringOpponent();
        PlayScroll.ApplySparringOpponentButton.Click += ApplySparringOpponent_Click;
        PlayScroll.ChooseComputerMoveButton.Click += ChooseComputerMove_Click;
        PlayScroll.AssessDestinationsButton.Click += AssessDestinations_Click;
        PlayScroll.OfferDrawButton.Click += OfferDraw_Click;
        PlayScroll.ClaimDrawButton.Click += ClaimDraw_Click;
        PlayScroll.ResignButton.Click += Resign_Click;
        PlayScroll.LegalMarkersButton.Click += LegalMarkers_Click;
        PlayScroll.AttackHeatmapToggle.Click += BoardAids_Click;
        PlayScroll.HangingPiecesToggle.Click += BoardAids_Click;
        PlayScroll.BlunderAlertsButton.Click += BlunderAlerts_Click;
        PlayScroll.PracticeAnalysisToggle.Click += PracticeAnalysis_Click;
        PlayScroll.QuickHintButton.Click += QuickHint_Click;
        PlayScroll.AdviceButton.Click += Advice_Click;
        PlayScroll.FirstVariationButton.Click += Variation_Click;
        PlayScroll.SecondVariationButton.Click += Variation_Click;
        PlayScroll.RetryEngineButton.Click += RetryEngine_Click;
        PlayScroll.PauseEngineMatchButton.Click += PauseEngineMatch_Click;
        PlayScroll.ProfilesButton.Click += Profiles_Click;
        PlayScroll.SavedGamesButton.Click += SavedGames_Click;

        HomePage.HomeProfileButton.Click += Profiles_Click;
        HomePage.HomeSettingsButton.Click += Settings_Click;
        HomePage.HomeContinueButton.Click += HomeContinue_Click;
        HomePage.HomeSavedGamesButton.Click += SavedGames_Click;
        HomePage.HomeFirstGameButton.Click += HomeFirstGame_Click;
        HomePage.HomeQuickPlayButton.Click += HomeQuickPlay_Click;
        HomePage.HomeRecommendedButton.Click += HomeRecommendedOpponent_Click;
        HomePage.HomeSwitchProfileButton.Click += Profiles_Click;
        HomePage.HomeLessonButton.Click += HomeLesson_Click;
        HomePage.HomeMistakeButton.Click += HomeMistake_Click;
        HomePage.HomeAnalysisBoardButton.Click += OpenStudy_Click;
        HomePage.HomeNewGameButton.Click += NewGame_Click;
        HomePage.HomePlayButton.Click += HomeDestination_Click;
        HomePage.HomeLearnButton.Click += HomeDestination_Click;
        HomePage.HomeAnalyzeButton.Click += HomeDestination_Click;
        HomePage.HomeProgressButton.Click += HomeDestination_Click;

        HomeDestinationPage.CloseHomeDestinationButton.Click += CloseHomeDestination_Click;
        HomeDestinationPage.PlayNewGameButton.Click += NewGame_Click;
        HomeDestinationPage.HomeSavedGamesButton.Click += SavedGames_Click;
        HomeDestinationPage.CustomPositionGameButton.Click += OpenStudy_Click;
        HomeDestinationPage.ImportLibraryPgnButton.Click += ImportLibraryPgn_Click;
        HomeDestinationPage.ApplyLibraryFiltersButton.Click += ApplyLibraryFilters_Click;
        HomeDestinationPage.ClearLibraryFiltersButton.Click += ClearLibraryFilters_Click;
        HomeDestinationPage.LearnIntroductionButton.Click += HomeIntroduction_Click;
        HomeDestinationPage.LearnAssessmentButton.Click += HomeAssessment_Click;
        HomeDestinationPage.HomeFirstGameButton.Click += HomeFirstGame_Click;
        HomeDestinationPage.FirstChessLessonsButton.Click += FirstChessLessons_Click;
        HomeDestinationPage.RulesChessLessonsButton.Click += RulesChessLessons_Click;
        HomeDestinationPage.BeginningStrategyButton.Click += BeginningStrategy_Click;
        HomeDestinationPage.PuzzlePacksButton.Click += PuzzlePacks_Click;
        HomeDestinationPage.TacticalDrillsButton.Click += TacticalDrills_Click;
        HomeDestinationPage.PawnEndgamesButton.Click += PawnEndgames_Click;
        HomeDestinationPage.MatingVisualizationButton.Click += MatingVisualization_Click;
        HomeDestinationPage.FenChallengesButton.Click += FenChallenges_Click;
        HomeDestinationPage.CustomMateButton.Click += OpenStudy_Click;
        HomeDestinationPage.RepertoireTrainingButton.Click += RepertoireTraining_Click;
        HomeDestinationPage.PersonalPuzzlesButton.Click += PersonalPuzzles_Click;
        HomeDestinationPage.SavedPracticeButton.Click += SavedPractice_Click;
        HomeDestinationPage.OpenStudyButton.Click += OpenStudy_Click;
        HomeDestinationPage.StudyNewButton.Click += NewStudy_Click;
        HomeDestinationPage.RepertoireNewWhiteButton.Click += NewRepertoireStudy_Click;
        HomeDestinationPage.RepertoireNewBlackButton.Click += NewRepertoireStudy_Click;

        LessonPage.CloseLessonButton.Click += CloseLesson_Click;
        LessonPage.LessonPicker.SelectionChanged += LessonPicker_Changed;
        LessonPage.TacticalPiecePicker.SelectionChanged += TacticalPiecePicker_Changed;
        LessonPage.LoadFenChallengeButton.Click += LoadFenChallenge_Click;
        LessonPage.ShowFenExamplesButton.Click += ShowFenExamples_Click;
        LessonPage.ToggleLessonDiagram.Click += ToggleLessonDiagram_Click;
        LessonPage.RevealLessonAnswer.Click += RevealLessonAnswer_Click;
        LessonPage.NextLessonExercise.Click += NextLessonExercise_Click;

        AnalysisPage.CloseStudyButton.Click += CloseStudy_Click;
        AnalysisPage.OpenStudyMarksButton.Click += OpenStudyMarks_Click;
        AnalysisPage.StudyArrowTool.Click += StudyMarkTool_Click;
        AnalysisPage.StudyHighlightTool.Click += StudyMarkTool_Click;
        AnalysisPage.StudyApplyMarksButton.Click += ApplyStudyMarks_Click;
        AnalysisPage.StudyClearMarksButton.Click += ClearStudyMarks_Click;
        AnalysisPage.StudyCancelMarksButton.Click += CancelStudyMarks_Click;
        AnalysisPage.StudyStart.Click += StudyStep_Click;
        AnalysisPage.StudyPrevious.Click += StudyStep_Click;
        AnalysisPage.StudyNext.Click += StudyStep_Click;
        AnalysisPage.StudyReturnFromLine.Click += StudyReturnFromLine_Click;
        AnalysisPage.KeepStudyLineButton.Click += KeepStudyLine_Click;
        AnalysisPage.StudyPromoteButton.Click += StudyPromote_Click;
        AnalysisPage.StudyPromoteButton2.Click += StudyPromote_Click;
        AnalysisPage.StudyPromoteButton3.Click += StudyPromote_Click;
        AnalysisPage.StudyPromoteButton4.Click += StudyPromote_Click;
        AnalysisPage.SaveStudyButton.Click += SaveStudy_Click;
        AnalysisPage.EditStudyButton.Click += EditStudy_Click;
        AnalysisPage.StudyApplyEditButton.Click += ApplyStudyEdit_Click;
        AnalysisPage.StudyCancelEditButton.Click += CancelStudyEdit_Click;
        AnalysisPage.StudyClearEditButton.Click += ClearStudyEdit_Click;
        AnalysisPage.PlayStudyPositionButton.Click += PlayStudyPosition_Click;
        AnalysisPage.StudyOpeningExplorer.Expanded += StudyOpeningExplorer_Expanded;
        AnalysisPage.StudyMateLimit.SelectionChanged += StudyMateLimit_Changed;
        AnalysisPage.StudyMateSearchButton.Click += StudyMateSearch_Click;
        AnalysisPage.ApplyStudyAnnotationButton.Click += ApplyStudyAnnotation_Click;
        AnalysisPage.StudyImportTextButton.Click += ImportStudyText_Click;
        AnalysisPage.StudyExportTextButton.Click += ExportStudyText_Click;
        AnalysisPage.StudyOpenFileButton.Click += OpenStudyFile_Click;
        AnalysisPage.StudySaveFileButton.Click += SaveStudyFile_Click;

        ReviewPage.ReviewBackButton.Click += CloseReview_Click;
        ReviewPage.ReviewRetryButton.Click += RetryReview_Click;
        ReviewPage.SparReviewPositionButton.Click += SparReviewPosition_Click;
        AnalysisPage.LoadSparringFenButton.Click += LoadSparringFen_Click;
        AnalysisPage.LoadSparringPresetButton.Click += LoadSparringPreset_Click;
        ReviewPage.ReflectFirstCheckBox.Click += ReflectFirst_Click;
        ReviewPage.SaveReviewNoteButton.Click += async (_, _) => await SaveCurrentReviewNoteAsync(showStatus: true);
        ReviewPage.ExportReviewPgnButton.Click += ExportReviewPgn_Click;
        ReviewPage.ReviewDepthChoice.ValueChanged += (_, _) => RefreshReviewSearchButton();
        ReviewPage.ReviewShowEvaluation.IsCheckedChanged += (_, _) =>
        {
            if (_selectedTimelineMove?.Tag is int ply)
                RefreshMoveAnalysis(ply);
        };
        ReviewPage.ReviewBeforeButton.Click += ReviewPosition_Click;
        ReviewPage.ReviewPlayedButton.Click += ReviewPosition_Click;
        ReviewPage.ReviewBetterButton.Click += ReviewPosition_Click;
        ReviewPage.ReviewPromoteButton.Click += ReviewPromote_Click;
        ReviewPage.ReviewPromoteButton2.Click += ReviewPromote_Click;
        ReviewPage.ReviewPromoteButton3.Click += ReviewPromote_Click;
        ReviewPage.ReviewPromoteButton4.Click += ReviewPromote_Click;
        ReviewPage.ReviewPracticeButton.Click += StartReviewPractice_Click;
        ReviewPage.FindBetterMovesButton.Click += FindBetterMoves_Click;
        ReviewPage.BetterMoveContinueButton.Click += BetterMoveContinue_Click;
        ReviewPage.ReviewRevealButton.Click += RevealReviewMove_Click;
        ReviewPage.PlayRefutationButton.Click += PlayRefutation_Click;
        ReviewPage.ResetRefutationButton.Click += PlayRefutation_Click;
        ReviewPage.RetryRefutationButton.Click += RetryRefutation_Click;
        ReviewPage.SavePracticeButton.Click += SavePractice_Click;
        ReviewPage.ReviewPreviousButton.Click += PreviousMistake_Click;
        ReviewPage.ReviewNextButton.Click += NextMistake_Click;

        DecisionOverlay.QueenButton.Click += Promote_Click;
        DecisionOverlay.RookButton.Click += Promote_Click;
        DecisionOverlay.BishopButton.Click += Promote_Click;
        DecisionOverlay.KnightButton.Click += Promote_Click;
        DecisionOverlay.CancelDecisionButton.Click += CancelDecision_Click;
        DecisionOverlay.ConfirmNewGameButton.Click += ConfirmNewGame_Click;
        DecisionOverlay.ConfirmMatchDecisionButton.Click += ConfirmMatchDecision_Click;

        SettingsPage.CloseSettingsButton.Click += CloseSettings_Click;
        SettingsPage.SettingsHomeButton.Click += SettingsHome_Click;
        SettingsPage.SaveAppearanceButton.Click += SaveAppearance_Click;
        SettingsPage.SaveDefaultEngineButton.Click += SaveDefaultEngine_Click;
        SettingsPage.DownloadStockfishButton.Click += async (_, _) => await DownloadEngineAsync(ComputerEngine.StockfishId, "Stockfish");
        SettingsPage.DownloadBerserkButton.Click += async (_, _) => await DownloadEngineAsync(ComputerEngine.BerserkId, "Berserk");
        SettingsPage.DownloadLeelaButton.Click += async (_, _) => await DownloadEngineAsync(ComputerEngine.LeelaId, "Leela Chess Zero");
        SettingsPage.CheckEnginesButton.Click += CheckEngines_Click;
        SettingsPage.AddEngineButton.Click += AddEngine_Click;
        SettingsPage.ExportBackupButton.Click += ExportBackup_Click;
        SettingsPage.ChooseBackupButton.Click += ChooseBackup_Click;
        SettingsPage.CancelBackupButton.Click += CancelBackup_Click;
        SettingsPage.ApplyBackupButton.Click += ApplyBackup_Click;
        SettingsPage.ReplayIntroductionButton.Click += ReplayIntroduction_Click;

        IntroductionPage.PracticeE4.Click += PracticeE4_Click;
        IntroductionPage.PracticeE2.Click += PracticeE2_Click;
        IntroductionPage.IntroductionExperience.SelectionChanged += IntroductionExperience_Changed;
        IntroductionPage.StartAssessment.Click += StartAssessment_Click;
        IntroductionPage.IntroductionSkip.Click += IntroductionSkip_Click;
        IntroductionPage.IntroductionBack.Click += IntroductionBack_Click;
        IntroductionPage.IntroductionNext.Click += IntroductionNext_Click;
    }
}
