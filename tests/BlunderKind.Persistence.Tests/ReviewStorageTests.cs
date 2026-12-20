using BlunderKind.Application;
using BlunderKind.Domain;
using Xunit;

namespace BlunderKind.Persistence.Tests;

public sealed class ReviewStorageTests
{
    [Fact]
    public async Task SaveReviewNote_OverwritesOrRemovesOnlyTheOwnersCompletedMove()
    {
        string path = Path.Combine(Path.GetTempPath(), $"blunderkind-reflect-{Guid.NewGuid():N}.db");
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        SqliteChessGameStore store = new(path);
        Guid owner = (await store.ReadProfilesAsync(cancellation)).Active.Id;
        Guid other = (await store.CreateProfileAsync("Other reviewer", cancellation)).Id;
        ChessGameSave game = new(Guid.NewGuid(), DateTimeOffset.UtcNow, new(ChessTimeControl.Untimed, false),
            ["e2e4", "e7e5"], null, new(ChessEndReason.Resignation, ChessColor.White), false);
        try
        {
            await store.SaveAsync(owner, game with { Outcome = null }, cancellation);
            Assert.False(await store.SaveReviewNoteAsync(owner, game.Id, 1, "In progress", cancellation));
            await store.SaveAsync(owner, game, cancellation);
            Assert.False(await store.SaveReviewNoteAsync(owner, game.Id, 3, "Outside the game", cancellation));
            Assert.True(await store.SaveReviewNoteAsync(owner, game.Id, 1, "First idea", cancellation));
            Assert.True(await store.SaveReviewNoteAsync(owner, game.Id, 1, " Revised idea ", cancellation));
            Assert.True(await store.SaveReviewNoteAsync(owner, game.Id, 2, "Second move", cancellation));
            Assert.False(await store.SaveReviewNoteAsync(other, game.Id, 1, null, cancellation));
            Assert.False(await store.SaveReviewNoteAsync(other, game.Id, 2, "Wrong profile", cancellation));
            Assert.Empty(await store.ReadReviewNotesAsync(other, game.Id, cancellation));

            SqliteChessGameStore reopened = new(path);
            IReadOnlyDictionary<int, string> notes = await reopened.ReadReviewNotesAsync(owner, game.Id, cancellation);
            Assert.Equal("Revised idea", notes[1]);
            Assert.Equal("Second move", notes[2]);
            Assert.True(await reopened.SaveReviewNoteAsync(owner, game.Id, 1, "  ", cancellation));
            Assert.Equal("Second move", Assert.Single(await reopened.ReadReviewNotesAsync(owner, game.Id, cancellation)).Value);
        }
        finally
        {
            using Microsoft.Data.Sqlite.SqliteConnection pooled = new(
                new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true }.ToString());
            Microsoft.Data.Sqlite.SqliteConnection.ClearPool(pooled);
            File.Delete(path);
        }
    }

    [Fact]
    public async Task SaveReviewAndPractice_CompletedGame_RoundTripsAndRespectsProfileOwnership()
    {
        string path = Path.Combine(Path.GetTempPath(), $"blunderkind-review-{Guid.NewGuid():N}.db");
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        SqliteChessGameStore store = new(path);
        Guid owner = (await store.ReadProfilesAsync(cancellation)).Active.Id;
        Guid other = (await store.CreateProfileAsync("Other reviewer", cancellation)).Id;
        ChessGameSave game = new(Guid.NewGuid(), DateTimeOffset.UtcNow, new(ChessTimeControl.Untimed, false),
            ["g2g4"], null, new(ChessEndReason.Resignation, ChessColor.Black), false);
        ChessPosition before = new("4k3/8/8/8/8/8/6P1/4K3 w - - 0 1", ChessColor.White, 0, "before");
        ChessPosition played = new("4k3/8/8/8/6P1/8/8/4K3 b - - 0 1", ChessColor.Black, 0, "played");
        ChessPosition better = new("4k3/8/8/8/8/6P1/8/4K3 b - - 0 1", ChessColor.Black, 0, "better");
        ReviewMistake mistake = new(1, before, played, better, "g2g4", "g2g3", "g4", "g3", "Allowed forced mate");
        GameReview legacy = new(1, game.Moves, ["g4"], [before, played], [mistake]);
        GameReview review = legacy with
        {
            Version = GameReview.CurrentVersion,
            Depth = 13,
            Analysis = [new(ReviewMoveGrade.Blunder, new("g2g3", 12, null, ["g2g3"]), null, null, -1, null,
                "g3", ["e8e7"], ["Ke7"], ReviewMotif.AllowedMate)]
        };
        SavedPractice item = new(game.Id, DateTimeOffset.UtcNow, mistake);

        try
        {
            await store.SaveAsync(owner, game, cancellation);
            await store.SaveReviewAsync(owner, game.Id, legacy, cancellation);
            GameReview restoredLegacy = Assert.IsType<GameReview>(await store.ReadReviewAsync(owner, game.Id, cancellation));
            Assert.True(restoredLegacy.Matches(game));
            Assert.Empty(restoredLegacy.Analysis);
            await store.SetSavedPracticeAsync(owner, item, true, cancellation);
            await store.SetSavedPracticeAsync(owner, item, true, cancellation);

            await store.SaveReviewAsync(owner, game.Id, review, cancellation);

            SqliteChessGameStore reopened = new(path);
            GameReview restored = Assert.IsType<GameReview>(await reopened.ReadReviewAsync(owner, game.Id, cancellation));
            Assert.True(restored.Matches(game));
            Assert.Equal(review.Positions, restored.Positions);
            Assert.Equal(13, restored.Depth);
            ReviewMoveAnalysis analysis = Assert.IsType<ReviewMoveAnalysis>(Assert.Single(restored.Analysis));
            Assert.Equal(ReviewMoveGrade.Blunder, analysis.Grade);
            Assert.Equal(["g2g3"], analysis.Best.Continuation);
            Assert.Equal(["e8e7"], analysis.Refutation);
            Assert.Equal(ReviewMotif.AllowedMate, analysis.Motif);
            Assert.Equal(mistake, Assert.Single(restored.Mistakes));
            Assert.False(restored.Matches(game with { Moves = ["g2g3"] }));
            Assert.Equal(item, Assert.Single(await reopened.ReadSavedPracticeAsync(owner, game.Id, cancellation)));
            Assert.Null(await reopened.ReadReviewAsync(other, game.Id, cancellation));
            Assert.Empty(await reopened.ReadSavedPracticeAsync(other, cancellationToken: cancellation));
            await Assert.ThrowsAsync<InvalidOperationException>(() => reopened.SaveReviewAsync(other, game.Id, review, cancellation));
            await Assert.ThrowsAsync<InvalidOperationException>(() => reopened.SetSavedPracticeAsync(other, item, true, cancellation));

            Assert.Empty(await reopened.ReadPersonalPuzzlesAsync(owner, cancellation));
            IReadOnlyList<ReviewWeakness> mateOnly = await reopened.ReadReviewWeaknessesAsync(owner, cancellation);
            Assert.Equal(2, mateOnly.Count);
            Assert.All(mateOnly, weakness => Assert.Null(weakness.AverageLoss));
            Assert.Empty(await reopened.ReadReviewWeaknessesAsync(other, cancellation));
            GameReview scored = review with
            {
                Analysis = [analysis with
                {
                    Best = new("g2g3", 200, null, ["g2g3", "e8e7", "e1e2"]),
                    Alternative = new("g2g4", 80, null, ["g2g4"]),
                    PlayedCentipawns = 20,
                    PlayedMateIn = null,
                    CentipawnLoss = 179,
                    Motif = ReviewMotif.HangingPiece
                }]
            };
            Assert.Empty(PersonalPuzzle.FromReview(game, scored));
            scored = scored with { Analysis = [scored.Analysis[0]! with { CentipawnLoss = 180 }] };
            Assert.Empty(PersonalPuzzle.FromReview(game with { Outcome = null }, scored));
            Assert.Empty(PersonalPuzzle.FromReview(game with { Settings = game.Settings with { PlayerColor = ChessColor.Black } }, scored));
            Assert.Empty(PersonalPuzzle.FromReview(game, scored with
            {
                Analysis = [scored.Analysis[0]! with { Alternative = new("g2g4", 81, null, ["g2g4"]) }]
            }));

            await reopened.SaveReviewAsync(owner, game.Id, scored, cancellation);
            PersonalPuzzleReview due = Assert.Single(await reopened.ReadPersonalPuzzlesAsync(owner, cancellation));
            Assert.Equal(["g2g3", "e8e7", "e1e2"], due.Puzzle.Solution);
            IReadOnlyList<ReviewWeakness> weaknesses = await reopened.ReadReviewWeaknessesAsync(owner, cancellation);
            Assert.Equal(new(ReviewGamePhase.Endgame, null), weaknesses[0].Key);
            Assert.Equal(new(null, ReviewMotif.HangingPiece), weaknesses[1].Key);
            Assert.All(weaknesses, weakness =>
            {
                Assert.Equal(1, weakness.Count);
                Assert.Equal(180d, weakness.AverageLoss);
                Assert.True(weakness.Key.Matches(due.Puzzle));
            });
            Assert.False(new ReviewWeaknessKey(ReviewGamePhase.Opening, null).Matches(due.Puzzle));
            Assert.False(new ReviewWeaknessKey(null, ReviewMotif.MissedMate).Matches(due.Puzzle));
            Assert.Equal(SpacedReviewSchedule.New(due.Schedule.DueAt), due.Schedule);
            Assert.True(due.Schedule.DueAt <= DateTimeOffset.UtcNow);
            Assert.Empty(await reopened.ReadPersonalPuzzlesAsync(other, cancellation));

            SpacedReviewSchedule tomorrow = due.Schedule with { Repetitions = 1, IntervalDays = 1, DueAt = due.Schedule.DueAt.AddDays(1) };
            Assert.False(await reopened.UpdatePersonalPuzzleAsync(other, due, tomorrow, cancellation));
            Assert.True(await reopened.UpdatePersonalPuzzleAsync(owner, due, tomorrow, cancellation));
            Assert.False(await reopened.UpdatePersonalPuzzleAsync(owner, due, tomorrow, cancellation));
            await reopened.SaveReviewAsync(owner, game.Id, scored, cancellation);
            PersonalPuzzleReview scheduled = Assert.Single(await new SqliteChessGameStore(path).ReadPersonalPuzzlesAsync(owner, cancellation));
            Assert.Equal(due.Puzzle.Id, scheduled.Puzzle.Id);
            Assert.Equal(tomorrow, scheduled.Schedule);
            Assert.Equal(due.Revision + 1, scheduled.Revision);

            await reopened.SetSavedPracticeAsync(owner, item, false, cancellation);

            Assert.Empty(await reopened.ReadSavedPracticeAsync(owner, cancellationToken: cancellation));
            Assert.NotNull(await reopened.ReadReviewAsync(owner, game.Id, cancellation));
        }
        finally
        {
            using Microsoft.Data.Sqlite.SqliteConnection pooled = new(
                new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true }.ToString());
            Microsoft.Data.Sqlite.SqliteConnection.ClearPool(pooled);
            File.Delete(path);
        }
    }
}
