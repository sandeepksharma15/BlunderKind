using BlunderKind.Application;
using BlunderKind.Domain;
using Microsoft.Data.Sqlite;
using Xunit;

namespace BlunderKind.Persistence.Tests;

public sealed class RepertoireReviewTests
{
    [Fact]
    public async Task SaveReview_ReopensForOwnerAndRejectsStaleProgress()
    {
        string path = Path.Combine(Path.GetTempPath(), $"blunderkind-review-{Guid.NewGuid():N}.db");
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        try
        {
            SqliteChessGameStore store = new(path);
            Guid owner = (await store.ReadProfilesAsync(cancellation)).Active.Id;
            Guid guest = (await store.CreateProfileAsync("Learner", cancellation)).Id;
            AnalysisStudyEntry black = new(Guid.NewGuid(), "French") { RepertoireSide = ChessColor.Black };
            const string line = "1. e4 e6 *";
            await store.SaveAnalysisStudyAsync(owner, black, line, cancellation);
            await store.SaveAnalysisStudyAsync(owner, new(Guid.NewGuid(), "Study"), "*", cancellation);

            DateTimeOffset date = new(2026, 12, 18, 13, 0, 0, TimeSpan.Zero);
            RepertoireReview first = new("key", 1, date) { IntervalDays = 1, EaseFactor = 2.6, Attempts = 1, CorrectAttempts = 1 };
            RepertoireReview next = new("key", 2, date.AddDays(6)) { IntervalDays = 6, EaseFactor = 2.7, Attempts = 2, CorrectAttempts = 2 };
            Assert.True(await store.SaveRepertoireReviewAsync(owner, first, null, cancellation));
            Assert.True(await store.SaveRepertoireReviewAsync(owner, next, first, cancellation));
            Assert.False(await store.SaveRepertoireReviewAsync(owner, first, null, cancellation));
            Assert.False(await store.SaveRepertoireReviewAsync(owner, first, first, cancellation));
            Assert.False(await store.SaveRepertoireReviewAsync(owner, first, next with { Attempts = 1 }, cancellation));

            SqliteChessGameStore reopened = new(path);
            Assert.Equal(next, Assert.Single(await reopened.ReadRepertoireReviewsAsync(owner, cancellation)));
            Assert.Empty(await reopened.ReadRepertoireReviewsAsync(guest, cancellation));
            Assert.Empty(await reopened.ReadRepertoireStudiesAsync(guest, cancellation));
            Assert.Equal(new RepertoireStudy(black, line), Assert.Single(await reopened.ReadRepertoireStudiesAsync(owner, cancellation)));
        }
        finally
        {
            using SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true }.ToString());
            SqliteConnection.ClearPool(connection);
            File.Delete(path);
        }
    }
}
