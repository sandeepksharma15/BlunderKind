using BlunderKind.Application;
using BlunderKind.Domain;
using Microsoft.Data.Sqlite;

namespace BlunderKind.Persistence;

public sealed partial class SqliteChessGameStore
{
    public Task<IReadOnlyList<RepertoireStudy>> ReadRepertoireStudiesAsync(Guid profileId, CancellationToken cancellationToken = default)
        => RunAsync<IReadOnlyList<RepertoireStudy>>(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT id, name, repertoire_side, pgn FROM analysis_studies
                WHERE profile_id = $profile AND repertoire_side IS NOT NULL
                ORDER BY updated DESC, id DESC
                """;
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            using SqliteDataReader reader = command.ExecuteReader();
            List<RepertoireStudy> studies = [];
            while (reader.Read())
            {
                AnalysisStudyEntry entry = new(Guid.Parse(reader.GetString(0)), reader.GetString(1))
                {
                    RepertoireSide = (ChessColor)reader.GetInt32(2)
                };
                studies.Add(new(entry, reader.GetString(3)));
            }

            return studies;
        }, cancellationToken);

    public Task<IReadOnlyList<RepertoireReview>> ReadRepertoireReviewsAsync(Guid profileId, CancellationToken cancellationToken = default)
        => RunAsync<IReadOnlyList<RepertoireReview>>(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT r.card_key, r.level, r.due, COALESCE(s.interval_days, 0), COALESCE(s.ease, 2.5),
                    COALESCE(s.attempts, 0), COALESCE(s.correct, 0)
                FROM repertoire_reviews AS r LEFT JOIN repertoire_review_stats AS s
                    ON s.profile_id = r.profile_id AND s.card_key = r.card_key
                WHERE r.profile_id = $profile
                """;
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            using SqliteDataReader reader = command.ExecuteReader();
            List<RepertoireReview> reviews = [];
            while (reader.Read())
            {
                reviews.Add(new(reader.GetString(0), reader.GetInt32(1), new DateTimeOffset(reader.GetInt64(2), TimeSpan.Zero))
                {
                    IntervalDays = reader.GetInt32(3), EaseFactor = reader.GetDouble(4),
                    Attempts = reader.GetInt32(5), CorrectAttempts = reader.GetInt32(6)
                });
            }

            return reviews;
        }, cancellationToken);

    public Task<bool> SaveRepertoireReviewAsync(Guid profileId, RepertoireReview review, RepertoireReview? previous,
        CancellationToken cancellationToken = default)
        => RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteTransaction transaction = connection.BeginTransaction();
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            if (previous is null)
            {
                command.CommandText = """
                    INSERT INTO repertoire_reviews (profile_id, card_key, level, due) VALUES ($profile, $key, $level, $due)
                    ON CONFLICT(profile_id, card_key) DO NOTHING
                    """;
            }
            else
            {
                command.CommandText = """
                    UPDATE repertoire_reviews SET level = $level, due = $due
                    WHERE profile_id = $profile AND card_key = $key AND level = $previousLevel AND due = $previousDue
                    AND COALESCE((SELECT attempts FROM repertoire_review_stats WHERE profile_id = $profile AND card_key = $key), 0)
                        = $previousAttempts
                    """;
                command.Parameters.AddWithValue("$previousLevel", previous.Level);
                command.Parameters.AddWithValue("$previousDue", previous.DueAt.UtcTicks);
                command.Parameters.AddWithValue("$previousAttempts", previous.Attempts);
            }

            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            command.Parameters.AddWithValue("$key", review.CardKey);
            command.Parameters.AddWithValue("$level", review.Level);
            command.Parameters.AddWithValue("$due", review.DueAt.UtcTicks);
            if (command.ExecuteNonQuery() != 1)
                return false;

            command.Parameters.Clear();
            command.CommandText = """
                INSERT INTO repertoire_review_stats (profile_id, card_key, interval_days, ease, attempts, correct)
                VALUES ($profile, $key, $interval, $ease, $attempts, $correct)
                ON CONFLICT(profile_id, card_key) DO UPDATE SET interval_days = excluded.interval_days,
                    ease = excluded.ease, attempts = excluded.attempts, correct = excluded.correct
                """;
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            command.Parameters.AddWithValue("$key", review.CardKey);
            command.Parameters.AddWithValue("$interval", review.IntervalDays);
            command.Parameters.AddWithValue("$ease", review.EaseFactor);
            command.Parameters.AddWithValue("$attempts", review.Attempts);
            command.Parameters.AddWithValue("$correct", review.CorrectAttempts);
            command.ExecuteNonQuery();
            transaction.Commit();
            return true;
        }, cancellationToken);

    private static void MigrateRepertoireReviews(SqliteCommand command)
    {
        command.CommandText = """
            CREATE TABLE repertoire_reviews (
                profile_id TEXT NOT NULL REFERENCES local_profiles(id) ON DELETE CASCADE,
                card_key TEXT NOT NULL, level INTEGER NOT NULL CHECK (level >= 0), due INTEGER NOT NULL,
                PRIMARY KEY (profile_id, card_key)
            );
            PRAGMA user_version = 12;
            """;
        command.ExecuteNonQuery();
    }

    private static void MigrateRepertoireReviewStats(SqliteCommand command)
    {
        command.CommandText = """
            CREATE TABLE repertoire_review_stats (
                profile_id TEXT NOT NULL,
                card_key TEXT NOT NULL,
                interval_days INTEGER NOT NULL CHECK (interval_days >= 0),
                ease REAL NOT NULL CHECK (ease >= 1.3),
                attempts INTEGER NOT NULL CHECK (attempts >= 0),
                correct INTEGER NOT NULL CHECK (correct BETWEEN 0 AND attempts),
                PRIMARY KEY (profile_id, card_key),
                FOREIGN KEY (profile_id, card_key) REFERENCES repertoire_reviews(profile_id, card_key) ON DELETE CASCADE
            );
            PRAGMA user_version = 20;
            """;
        command.ExecuteNonQuery();
    }

}
