using System.Text.Json;
using BlunderKind.Application;
using Microsoft.Data.Sqlite;

namespace BlunderKind.Persistence;

public sealed partial class SqliteChessGameStore
{
    public Task<GameReview?> ReadReviewAsync(Guid profileId, Guid gameId, CancellationToken cancellationToken = default)
        => RunAsync<GameReview?>(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT r.data FROM game_reviews AS r JOIN chess_saves AS g ON g.id = r.game_id
                WHERE g.profile_id = $profile AND g.finished = 1 AND g.id = $game
                """;
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            command.Parameters.AddWithValue("$game", gameId.ToString("D"));
            if (command.ExecuteScalar() is not string data)
                return null;

            try
            {
                return JsonSerializer.Deserialize(data, GameSaveJsonContext.Default.GameReview);
            }
            catch (JsonException)
            {
                return null;
            }
        }, cancellationToken);

    public Task<IReadOnlySet<Guid>> ReadReviewedGameIdsAsync(Guid profileId, CancellationToken cancellationToken = default)
        => RunAsync<IReadOnlySet<Guid>>(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT r.game_id FROM game_reviews AS r JOIN chess_saves AS g ON g.id = r.game_id
                WHERE g.profile_id = $profile AND g.finished = 1
                """;
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            using SqliteDataReader rows = command.ExecuteReader();
            HashSet<Guid> reviewed = [];
            while (rows.Read())
                reviewed.Add(Guid.Parse(rows.GetString(0)));

            return reviewed;
        }, cancellationToken);

    public Task<IReadOnlyList<ReviewWeakness>> ReadReviewWeaknessesAsync(Guid profileId, CancellationToken cancellationToken = default)
        => RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT g.data, r.data FROM game_reviews AS r JOIN chess_saves AS g ON g.id = r.game_id
                WHERE g.profile_id = $profile AND g.finished = 1
                """;
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            using SqliteDataReader rows = command.ExecuteReader();
            ReviewWeaknesses weaknesses = new();
            while (rows.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (JsonSerializer.Deserialize(rows.GetString(0), GameSaveJsonContext.Default.ChessGameSave) is { } game
                        && JsonSerializer.Deserialize(rows.GetString(1), GameSaveJsonContext.Default.GameReview) is { } review)
                        weaknesses.Add(game, review);
                }
                catch (JsonException)
                {
                    // A damaged cached review should not hide results from other games.
                }
            }

            return weaknesses.Summarize();
        }, cancellationToken);

    public Task SaveReviewAsync(Guid profileId, Guid gameId, GameReview review, CancellationToken cancellationToken = default)
        => RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteTransaction transaction = connection.BeginTransaction();
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                SELECT data FROM chess_saves WHERE id = $game AND profile_id = $profile AND finished = 1
                """;
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            command.Parameters.AddWithValue("$game", gameId.ToString("D"));
            if (command.ExecuteScalar() is not string data
                || JsonSerializer.Deserialize(data, GameSaveJsonContext.Default.ChessGameSave) is not { } game)
                throw new InvalidOperationException("The completed game is unavailable on this profile.");

            command.CommandText = """
                INSERT INTO game_reviews (game_id, data) VALUES ($game, $data)
                ON CONFLICT(game_id) DO UPDATE SET data = excluded.data
                """;
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$game", gameId.ToString("D"));
            command.Parameters.AddWithValue("$data", JsonSerializer.Serialize(review, GameSaveJsonContext.Default.GameReview));
            command.ExecuteNonQuery();

            SeedPersonalPuzzles(connection, transaction, profileId, game with { Id = gameId }, review, cancellationToken);
            transaction.Commit();
            return true;
        }, cancellationToken);

    public Task<IReadOnlyList<SavedPractice>> ReadSavedPracticeAsync(Guid profileId, Guid? gameId = null,
        CancellationToken cancellationToken = default)
        => RunAsync<IReadOnlyList<SavedPractice>>(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT data FROM saved_practice WHERE profile_id = $profile AND ($game IS NULL OR game_id = $game)
                ORDER BY saved_at DESC, game_id, ply
                """;
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            command.Parameters.AddWithValue("$game", (object?)gameId?.ToString("D") ?? DBNull.Value);
            using SqliteDataReader reader = command.ExecuteReader();
            List<SavedPractice> practices = [];
            while (reader.Read())
            {
                if (JsonSerializer.Deserialize(reader.GetString(0), GameSaveJsonContext.Default.SavedPractice) is { } item)
                    practices.Add(item);
            }

            return practices;
        }, cancellationToken);

    public Task SetSavedPracticeAsync(Guid profileId, SavedPractice practice, bool saved, CancellationToken cancellationToken = default)
        => RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            command.Parameters.AddWithValue("$game", practice.GameId.ToString("D"));
            command.Parameters.AddWithValue("$ply", practice.Mistake.Ply);
            if (saved)
            {
                command.CommandText = """
                    INSERT INTO saved_practice (profile_id, game_id, ply, saved_at, data)
                    SELECT profile_id, id, $ply, $saved, $data
                    FROM chess_saves WHERE id = $game AND profile_id = $profile AND finished = 1
                    ON CONFLICT(profile_id, game_id, ply) DO UPDATE SET saved_at = excluded.saved_at, data = excluded.data
                    """;
                command.Parameters.AddWithValue("$saved", practice.SavedAt.UtcTicks);
                command.Parameters.AddWithValue("$data", JsonSerializer.Serialize(practice, GameSaveJsonContext.Default.SavedPractice));
                if (command.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("The completed game is unavailable on this profile.");
            }
            else
            {
                command.CommandText = "DELETE FROM saved_practice WHERE profile_id = $profile AND game_id = $game AND ply = $ply";
                command.ExecuteNonQuery();
            }

            return true;
        }, cancellationToken);

    private static void MigrateReviews(SqliteCommand command)
    {
        command.CommandText = """
            CREATE TABLE game_reviews (
                game_id TEXT PRIMARY KEY REFERENCES chess_saves(id) ON DELETE CASCADE, data TEXT NOT NULL
            );
            CREATE TABLE saved_practice (
                profile_id TEXT NOT NULL REFERENCES local_profiles(id) ON DELETE CASCADE,
                game_id TEXT NOT NULL REFERENCES chess_saves(id) ON DELETE CASCADE,
                ply INTEGER NOT NULL CHECK (ply > 0),
                saved_at INTEGER NOT NULL, data TEXT NOT NULL,
                PRIMARY KEY (profile_id, game_id, ply)
            );
            PRAGMA user_version = 5;
            """;
        command.ExecuteNonQuery();
    }
}
