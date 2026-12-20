using BlunderKind.Application;
using BlunderKind.Domain;
using Xunit;

namespace BlunderKind.Rules.Tests;

public sealed class AnalysisStudyTests
{
    [Fact]
    public void FromPgnCollection_PreservesGameBoundariesCommentsAndNag()
    {
        const string pgn = """
            [Event "Club night"]
            [White "Riley"]
            [Date "2026.02.07"]
            [Result "1-0"]

            1. e4 $14 {The text [Event "fake"] and 0-1 stay in this comment.} (1. d4 $1) e5 1-0 {End of the game.}

            [Event "Training"]
            [Black "Jordan"]
            [Result "0-1"]

            1. f3 e5 2. g4 Qh4# 0-1
            """;
        IReadOnlyList<AnalysisStudy> games = AnalysisStudy.FromPgnCollection(ChessGame.LoadPosition, pgn, TestContext.Current.CancellationToken);
        Assert.Equal(2, games.Count);
        string first = games[0].ToPgn();
        Assert.Contains("$14", first);
        Assert.Contains("{The text [Event \"fake\"] and 0-1 stay in this comment.}", first);
        Assert.Contains("{End of the game.}", first);
        AnalysisStudy reopened = AnalysisStudy.FromPgn(ChessGame.LoadPosition, first);
        Assert.Contains((byte)1, reopened.Root.Variations[1].AnnotationGlyphs);
        Assert.Contains("Qh4# 0-1", games[1].ToPgn());
        Assert.Throws<FormatException>(() => AnalysisStudy.FromPgn(ChessGame.LoadPosition, pgn));

        GameLibraryMetadata metadata = GameLibraryMetadata.FromPgn("One", AnalysisStudy.ReadPgnTags(first));
        GameLibraryFilter filter = new("riley", new DateOnly(2026, 2, 7), new DateOnly(2026, 2, 7), GameLibraryResult.WhiteWon, null);
        Assert.True(filter.Matches(metadata));
        Assert.False((filter with { To = new DateOnly(2026, 2, 6) }).Matches(metadata));
        Assert.False((filter with { Reviewed = true }).Matches(metadata));
        Assert.False((filter with { Result = GameLibraryResult.BlackWon }).Matches(metadata));
    }

    [Fact]
    public void FromCompletedGame_ExportsResultAndPerPlyReflectionNotes()
    {
        ChessGameSave game = new(Guid.NewGuid(), DateTimeOffset.UtcNow, new(ChessTimeControl.Untimed, false),
            ["f2f3", "e7e5", "g2g4", "d8h4"], null, new(ChessEndReason.Checkmate, ChessColor.Black), false);
        Dictionary<int, string> notes = new()
        {
            [1] = "I weakened the diagonal.",
            [4] = "The queen delivered mate."
        };

        string pgn = AnalysisStudy.FromCompletedGame(ChessGame.LoadPosition, game, notes).ToPgn();
        Assert.Contains("[Result \"0-1\"]", pgn);
        Assert.Contains("f3 {I weakened the diagonal.}", pgn);
        Assert.Contains("Qh4# {The queen delivered mate.}", pgn);
        AnalysisStudy restored = AnalysisStudy.FromPgn(ChessGame.LoadPosition, pgn);
        Assert.Equal("I weakened the diagonal.", restored.Root.Next?.Note);
        Assert.Null(restored.Root.Next?.Next?.Note);
        Assert.Equal("The queen delivered mate.", restored.Root.Next?.Next?.Next?.Next?.Note);
    }

    [Fact]
    public void FromPgn_NestedVariations_RoundTripAndNavigate()
    {
        const string pgn = "1. e4 (1. d4 d5 (1... Nf6)) e5 2. Nf3 *";
        AnalysisStudy imported = AnalysisStudy.FromPgn(ChessGame.FromFen, pgn);
        AnalysisStudy study = AnalysisStudy.FromPgn(ChessGame.FromFen, imported.ToPgn());

        Assert.Equal(["e4", "d4"], study.Root.Variations.Select(branch => branch.Notation));
        AnalysisNode alternative = study.Root.Variations[1];
        study.GoTo(alternative);
        Assert.Equal(["d5", "Nf6"], study.Current.Variations.Select(branch => branch.Notation));
        AnalysisNode reply = study.Current.Variations[1];
        study.GoTo(reply);
        Assert.Equal('n', study.Current.Position.ReadPieces()[21]);

        study.GoTo(alternative);
        Assert.Same(reply, study.Current.Next);
    }

    [Fact]
    public void ToPgn_BlackToMoveFromFen_PreservesSetupAndNumber()
    {
        const string fen = "4k3/7p/8/8/8/8/P7/4K3 b - - 0 23";
        AnalysisStudy study = new(ChessGame.FromFen, fen);

        Assert.True(study.TryPlay(new ChessMove("h7h6")));
        string pgn = study.ToPgn();
        AnalysisStudy imported = AnalysisStudy.FromPgn(ChessGame.FromFen, pgn);

        Assert.Contains("[SetUp \"1\"]", pgn);
        Assert.Contains("23... h6", pgn);
        Assert.Equal(fen, imported.Root.Position.Fen);
        Assert.Equal(study.Current.Position.Fen, imported.Root.Next!.Position.Fen);
    }

    [Fact]
    public void PreviewLine_FromCustomPosition_DoesNotChangeTheStudy()
    {
        const string fen = "4k3/7p/8/8/8/8/P7/4K3 b - - 0 23";
        AnalysisStudy study = new(ChessGame.FromFen, fen);

        IReadOnlyList<AnalysisNode> preview = study.PreviewLine(["h7h6", "a2a4"]);

        Assert.Equal(["h6", "a4"], preview.Select(node => node.Notation));
        Assert.Equal(ChessColor.White, preview[0].Position.SideToMove);
        Assert.Same(study.Root, study.Current);
        Assert.Empty(study.Root.Variations);
        Assert.DoesNotContain("h6", study.ToPgn());
    }

    private static readonly string[] _expected = ["d5", "Nf6"];

    [Fact]
    public void AddPreviewLine_ExistingBranch_KeepsAlternativesAndDoesNotDuplicateMoves()
    {
        AnalysisStudy study = AnalysisStudy.FromPgn(ChessGame.FromFen, "1. e4 (1. d4 d5) e5 *");
        IReadOnlyList<AnalysisNode> preview = study.PreviewLine(["d2d4", "g8f6", "c2c4"]);

        Assert.True(study.AddPreviewLine(preview));
        Assert.True(study.AddPreviewLine(preview));
        Assert.Same(study.Root, study.Current);
        Assert.Equal("d4", study.Current.Next!.Notation);

        AnalysisStudy restored = AnalysisStudy.FromPgn(ChessGame.FromFen, study.ToPgn());
        Assert.Equal(["e4", "d4"], restored.Root.Variations.Select(branch => branch.Notation));
        AnalysisNode d4 = restored.Root.Variations[1];
        Assert.Equal(_expected, d4.Variations.Select(branch => branch.Notation));
        Assert.Equal("c4", d4.Variations[1].Next!.Notation);
    }

    [Fact]
    public void FromPgn_AnnotationsInNestedBranches_RoundTripOnTheirOwnMoves()
    {
        const string pgn = "{Opening notes} 1.e4! {Main line} ( {Try d4} 1.d4?! d5 (1... Nf6 $2 {A risky reply})) 1... e5 $14 ;Center"
            + "\n2.Nf3 !! *";
        AnalysisStudy imported = AnalysisStudy.FromPgn(ChessGame.FromFen, pgn);
        AnalysisStudy study = AnalysisStudy.FromPgn(ChessGame.FromFen, imported.ToPgn());

        Assert.Equal("Opening notes", study.Root.Note);
        AnalysisNode e4 = study.Root.Variations[0];
        Assert.Equal("Main line", e4.Note);
        Assert.Equal((byte)1, e4.MoveMark);
        Assert.Equal("Center", e4.Next!.Note);
        Assert.Equal((byte)14, Assert.Single(e4.Next.AnnotationGlyphs));
        Assert.Equal((byte)3, e4.Next.Next!.MoveMark);

        AnalysisNode d4 = study.Root.Variations[1];
        Assert.Equal("Try d4", d4.Note);
        Assert.Equal((byte)6, d4.MoveMark);
        Assert.Equal("A risky reply", d4.Variations[1].Note);
        Assert.Equal((byte)2, d4.Variations[1].MoveMark);
        Assert.Null(d4.Variations[0].Note);
    }

    [Fact]
    public void AnnotateCurrentMove_MultilineNoteWithBrace_RoundTripsAndClearsOnlyTheMoveMark()
    {
        AnalysisStudy study = AnalysisStudy.FromPgn(ChessGame.FromFen, "1.e4 $1 $14 *");
        study.GoTo(study.Root.Variations[0]);
        const string note = "Center {e4}\n\nSecond idea: attack.";
        study.AnnotateCurrentMove(note, 2);
        string pgn = study.ToPgn();
        AnalysisStudy restored = AnalysisStudy.FromPgn(ChessGame.FromFen, pgn);
        restored.GoTo(restored.Root.Variations[0]);

        Assert.Contains("e4 $2 $14", pgn);
        Assert.Equal(note, restored.Current.Note);
        Assert.Equal((byte)2, restored.Current.MoveMark);
        restored.AnnotateCurrentMove("", 0);
        Assert.Null(restored.Current.Note);
        Assert.Equal((byte)14, Assert.Single(restored.Current.AnnotationGlyphs));
    }

    [Fact]
    public void FromPgn_BoardMarksInVariations_RoundTripAlongsideNotesAndGlyphs()
    {
        const string pgn = "{[%csl Ye4]} 1.e4! {Center plan [%cal Ge2e4][%csl Rd5]} (1.d4 {[%cal Bb1c3]}) e5 *";
        AnalysisStudy imported = AnalysisStudy.FromPgn(ChessGame.FromFen, pgn);
        AnalysisStudy restored = AnalysisStudy.FromPgn(ChessGame.FromFen, imported.ToPgn());

        Assert.Equal(new AnalysisBoardMark(StudyMarkColor.Yellow, "e4"), Assert.Single(restored.Root.BoardMarks));
        AnalysisNode e4 = restored.Root.Variations[0];
        Assert.Equal("Center plan", e4.Note);
        Assert.Equal((byte)1, e4.MoveMark);
        Assert.Contains(new AnalysisBoardMark(StudyMarkColor.Green, "e2", "e4"), e4.BoardMarks);
        Assert.Contains(new AnalysisBoardMark(StudyMarkColor.Red, "d5"), e4.BoardMarks);
        Assert.Equal(2, e4.BoardMarks.Count);
        Assert.Empty(e4.Next!.BoardMarks);
        AnalysisNode d4 = restored.Root.Variations[1];
        Assert.Equal(new AnalysisBoardMark(StudyMarkColor.Blue, "b1", "c3"), Assert.Single(d4.BoardMarks));
        Assert.Null(d4.Note);
    }

    [Fact]
    public void SetCurrentMoveBoardMarks_ReplaceAndClear_KeepOtherMoveAnnotations()
    {
        AnalysisStudy study = AnalysisStudy.FromPgn(ChessGame.FromFen, "1.e4! {Keep [%eval 0.15] and [%cal Ga1z9]} *");
        study.GoTo(study.Root.Variations[0]);
        AnalysisBoardMark mark = new(StudyMarkColor.Green, "e4");

        study.SetCurrentMoveBoardMarks([mark, mark]);
        Assert.Equal(mark, Assert.Single(study.Current.BoardMarks));
        Assert.Contains("[%csl Ge4]", study.ToPgn());
        study.SetCurrentMoveBoardMarks([]);

        AnalysisStudy restored = AnalysisStudy.FromPgn(ChessGame.FromFen, study.ToPgn());
        AnalysisNode e4 = restored.Root.Variations[0];
        Assert.Empty(e4.BoardMarks);
        Assert.Equal((byte)1, e4.MoveMark);
        Assert.Equal("Keep [%eval 0.15] and [%cal Ga1z9]", e4.Note);
    }

    [Theory]
    [InlineData("1. e4 (1. d4 *")]
    [InlineData("1. e4 * 1. d4 *")]
    public void FromPgn_InvalidMovetext_ReportsFormatError(string pgn)
        => Assert.Throws<FormatException>(() => AnalysisStudy.FromPgn(ChessGame.FromFen, pgn));

    [Fact]
    public void FromPgn_IllegalMove_ReportsItsNotationAndMoveNumber()
    {
        IllegalPgnMoveException error = Assert.Throws<IllegalPgnMoveException>(() =>
            AnalysisStudy.FromPgn(ChessGame.FromFen, "1. e5 *"));

        Assert.Equal("e5", error.Notation);
        Assert.Equal(1, error.MoveNumber);
    }

    [Theory]
    [InlineData("8/8/8/8/8/8/8/4K3 w - - 0 1")]
    [InlineData("8/8/8/8/8/8/4k3/4K3 w - - 0 1")]
    public void Constructor_InvalidFen_ReportsFormatError(string fen)
        => Assert.Throws<FormatException>(() => new AnalysisStudy(ChessGame.FromFen, fen));
}
