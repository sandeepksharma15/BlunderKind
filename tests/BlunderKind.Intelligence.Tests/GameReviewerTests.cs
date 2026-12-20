using BlunderKind.Application;
using BlunderKind.Domain;
using BlunderKind.Rules;
using Xunit;

namespace BlunderKind.Intelligence.Tests;

public sealed class GameReviewerTests
{
    [Fact]
    public void Reflect_ReplaysMovesWithoutEngineEvidence()
    {
        ChessGameSave game = new(Guid.NewGuid(), DateTimeOffset.UtcNow, new(ChessTimeControl.Untimed, false),
            ["f2f3", "e7e5", "g2g4", "d8h4"], null, new(ChessEndReason.Checkmate, ChessColor.Black), false);
        GameReview replay = GameReviewer.Reflect(game, () => new ChessGame(), ChessGame.LoadPosition, TestContext.Current.CancellationToken);

        Assert.True(replay.Matches(game));
        Assert.Equal(["f3", "e5", "g4", "Qh4#"], replay.Notation);
        Assert.Empty(replay.Analysis);
        Assert.Empty(replay.Mistakes);
    }

    [Fact]
    public async Task ReviewAsync_ForcedMateAllowed_ProvidesThePlayedAndBetterBoards()
    {
        ChessGameSave game = new(Guid.NewGuid(), DateTimeOffset.UtcNow,
            new(ChessTimeControl.Untimed, false, Rules: PlayRules.Unassisted),
            ["f2f3", "e7e5", "g2g4", "d8h4"], null, new(ChessEndReason.Checkmate, ChessColor.Black), false);
        Task<IReadOnlyList<ComputerMoveCandidates?>> Analyze(string[] moves, int count, int depth,
            IProgress<(int Done, int Total)> progress, CancellationToken cancellationToken)
        {
            Assert.Equal(game.Moves, moves);
            Assert.Equal(4, count);
            return Task.FromResult<IReadOnlyList<ComputerMoveCandidates?>>(
                [Score("f2f3", 10), Score("e7e5", 30), Score("e2e4", -40), Score("d8h4", 0, 1)]);
        }

        GameReview result = await GameReviewer.ReviewAsync(game, () => new ChessGame(),
            ChessGame.FromFen, Analyze, 11, new Progress<(int Done, int Total)>(), TestContext.Current.CancellationToken);

        ReviewMistake mistake = Assert.Single(result.Mistakes);
        Assert.Equal(3, mistake.Ply);
        Assert.Equal("Allowed forced mate", mistake.Reason);
        ReviewMoveAnalysis verdict = Assert.IsType<ReviewMoveAnalysis>(result.Analysis[2]);
        Assert.Equal(ReviewMoveGrade.Blunder, verdict.Grade);
        Assert.Equal(ReviewMotif.AllowedMate, verdict.Motif);
        Assert.Equal(["d8h4"], verdict.Refutation);
        Assert.Null(verdict.CentipawnLoss);
        Assert.Equal(ReviewMoveGrade.Best, result.Analysis[3]?.Grade);
        Assert.Equal("g4", mistake.PlayedNotation);
        Assert.Equal("e4", mistake.BetterNotation);
        Assert.Equal(ChessColor.White, mistake.Before.SideToMove);
        Assert.Equal(ChessColor.Black, mistake.BetterPosition.SideToMove);
        Assert.NotEqual(mistake.PlayedPosition.Fen, mistake.BetterPosition.Fen);
    }

    [Fact]
    public async Task ReviewAsync_CustomBlackStart_ReplaysMovesFromTheStoredPosition()
    {
        const string Fen = "7k/8/8/8/8/8/1P6/K7 b - - 0 23";
        GameSettings settings = new(ChessTimeControl.Untimed, false) { StartingFen = Fen };
        ChessGameSave game = new(Guid.NewGuid(), DateTimeOffset.UtcNow, settings,
            ["h8g7", "b2b4"], null, new(ChessEndReason.DrawAgreement), false);

        static Task<IReadOnlyList<ComputerMoveCandidates?>> Analyze(string[] moves, int count, int depth,
            IProgress<(int Done, int Total)> progress, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ComputerMoveCandidates?>>(
                [Score("h8g7", 0), Score("b2b4", 0), Score("g7f6", 0)]);

        GameReview result = await GameReviewer.ReviewAsync(game, () => new ChessGame(),
            ChessGame.FromFen, Analyze, 11, new Progress<(int Done, int Total)>(), TestContext.Current.CancellationToken);

        Assert.True(result.Matches(game));
        Assert.False(result.Matches(game with { Settings = settings with { StartingFen = AnalysisStudy.InitialFen } }));
        Assert.Equal(ChessColor.Black, result.Positions[0].SideToMove);
        Assert.Equal(23, result.Positions[0].FullmoveNumber);
        Assert.Equal(24, result.Positions[1].FullmoveNumber);
        Assert.Equal(["Kg7", "b4"], result.Notation);
    }

    [Theory]
    [InlineData(25, ReviewMoveGrade.Excellent)]
    [InlineData(26, ReviewMoveGrade.Good)]
    [InlineData(60, ReviewMoveGrade.Good)]
    [InlineData(61, ReviewMoveGrade.Inaccuracy)]
    [InlineData(120, ReviewMoveGrade.Inaccuracy)]
    [InlineData(121, ReviewMoveGrade.Mistake)]
    [InlineData(250, ReviewMoveGrade.Mistake)]
    [InlineData(251, ReviewMoveGrade.Blunder)]
    public async Task ReviewAsync_BlackMove_UsesMoverPerspectiveAndInclusiveThresholds(int loss, ReviewMoveGrade grade)
    {
        const string Fen = "7k/8/8/8/8/8/1P6/K7 b - - 0 23";
        GameSettings settings = new(ChessTimeControl.Untimed, false) { StartingFen = Fen };
        ChessGameSave game = new(Guid.NewGuid(), DateTimeOffset.UtcNow, settings,
            ["h8g7"], null, new(ChessEndReason.DrawAgreement), false);

        Task<IReadOnlyList<ComputerMoveCandidates?>> Analyze(string[] moves, int count, int depth,
            IProgress<(int Done, int Total)> progress, CancellationToken cancellationToken)
        {
            Assert.Equal(13, depth);
            return Task.FromResult<IReadOnlyList<ComputerMoveCandidates?>>(
                [Score("h8h7", -40), new("b2b4", [new("b2b4", loss + 40, null, ["b2b4", "a1a1"])])]);
        }

        GameReview result = await GameReviewer.ReviewAsync(game, () => new ChessGame(), ChessGame.FromFen,
            Analyze, 13, new Progress<(int Done, int Total)>(), TestContext.Current.CancellationToken);

        ReviewMoveAnalysis analysis = Assert.IsType<ReviewMoveAnalysis>(Assert.Single(result.Analysis));
        Assert.Equal(grade, analysis.Grade);
        Assert.Equal(loss, analysis.CentipawnLoss);
        Assert.Equal(-40 - loss, analysis.PlayedCentipawns);
        if (grade >= ReviewMoveGrade.Inaccuracy)
        {
            Assert.Equal(["b2b4"], analysis.Refutation);
            Assert.Equal(["b4"], analysis.RefutationNotation);
        }
        else
        {
            Assert.Empty(result.Mistakes);
        }
    }

    [Fact]
    public async Task ReviewAsync_UnrecapturableCapture_RecordsTheActualPieceAndSquare()
    {
        const string Fen = "4k3/8/8/8/4b3/8/3Q4/K7 w - - 0 1";
        GameSettings settings = new(ChessTimeControl.Untimed, false) { StartingFen = Fen };
        ChessGameSave game = new(Guid.NewGuid(), DateTimeOffset.UtcNow, settings,
            ["d2d3"], null, new(ChessEndReason.DrawAgreement), false);
        static Task<IReadOnlyList<ComputerMoveCandidates?>> Analyze(string[] moves, int count, int depth,
            IProgress<(int Done, int Total)> progress, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ComputerMoveCandidates?>>(
                [Score("d2d4", 850), new("e4d3", [new("e4d3", 0, null, ["e4d3", "a1a2"])])]);

        GameReview result = await GameReviewer.ReviewAsync(game, () => new ChessGame(), ChessGame.FromFen,
            Analyze, 11, new Progress<(int Done, int Total)>(), TestContext.Current.CancellationToken);

        ReviewMoveAnalysis analysis = Assert.IsType<ReviewMoveAnalysis>(Assert.Single(result.Analysis));
        Assert.Equal(ReviewMotif.HangingPiece, analysis.Motif);
        Assert.Equal('Q', analysis.CapturedPiece);
        Assert.Equal("d3", analysis.CaptureSquare);
        Assert.Equal(["Bxd3", "Ka2"], analysis.RefutationNotation);
    }

    private static ComputerMoveCandidates Score(string move, int centipawns, int? mate = null)
        => new(move, [new(move, centipawns, mate)]);
}
