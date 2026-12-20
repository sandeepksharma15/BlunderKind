using System.Text.Json;
using BlunderKind.Application;
using Microsoft.Data.Sqlite;

namespace BlunderKind.Persistence;

public sealed partial class SqliteChessGameStore
{
    public Task<IReadOnlyList<PersonalPuzzleReview>> ReadPersonalPuzzlesAsync(Guid profileId, CancellationToken cancellationToken = default)
        => RunAsync<IReadOnlyList<PersonalPuzzleReview>>(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT data, ease, interval_days, repetitions, due, revision FROM personal_puzzles
                WHERE profile_id = $profile ORDER BY due, game_id, ply
                """;
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            using SqliteDataReader rows = command.ExecuteReader();
            List<PersonalPuzzleReview> puzzles = [];
            while (rows.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (JsonSerializer.Deserialize(rows.GetString(0), GameSaveJsonContext.Default.PersonalPuzzle) is { } puzzle)
                {
                    puzzles.Add(new(puzzle, new(rows.GetDouble(1), rows.GetInt32(2), rows.GetInt32(3),
                        new(rows.GetInt64(4), TimeSpan.Zero)), rows.GetInt32(5)));
                }
            }

            return puzzles;
        }, cancellationToken);

    public Task<bool> UpdatePersonalPuzzleAsync(Guid profileId, PersonalPuzzleReview previous, SpacedReviewSchedule schedule,
        CancellationToken cancellationToken = default)
        => RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                UPDATE personal_puzzles SET ease = $ease, interval_days = $days, repetitions = $repetitions,
                    due = $due, revision = revision + 1
                WHERE profile_id = $profile AND game_id = $game AND ply = $ply AND revision = $revision
                """;
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            command.Parameters.AddWithValue("$game", previous.Puzzle.GameId.ToString("D"));
            command.Parameters.AddWithValue("$ply", previous.Puzzle.Ply);
            command.Parameters.AddWithValue("$revision", previous.Revision);
            command.Parameters.AddWithValue("$ease", schedule.EaseFactor);
            command.Parameters.AddWithValue("$days", schedule.IntervalDays);
            command.Parameters.AddWithValue("$repetitions", schedule.Repetitions);
            command.Parameters.AddWithValue("$due", schedule.DueAt.UtcTicks);
            return command.ExecuteNonQuery() == 1;
        }, cancellationToken);

    private static void SeedPersonalPuzzles(SqliteConnection connection, SqliteTransaction transaction, Guid profileId,
        ChessGameSave game, GameReview review, CancellationToken cancellationToken)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO personal_puzzles (game_id, ply, profile_id, data, due)
            VALUES ($game, $ply, $profile, $data, $due) ON CONFLICT(game_id, ply) DO NOTHING
            """;
        command.Parameters.AddWithValue("$game", game.Id.ToString("D"));
        command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
        command.Parameters.AddWithValue("$due", DateTimeOffset.UtcNow.UtcTicks);
        SqliteParameter ply = command.Parameters.Add("$ply", SqliteType.Integer);
        SqliteParameter data = command.Parameters.Add("$data", SqliteType.Text);
        foreach (PersonalPuzzle puzzle in PersonalPuzzle.FromReview(game, review))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ply.Value = puzzle.Ply;
            data.Value = JsonSerializer.Serialize(puzzle, GameSaveJsonContext.Default.PersonalPuzzle);
            command.ExecuteNonQuery();
        }
    }

    private static void MigratePersonalPuzzles(SqliteCommand command)
    {
        command.CommandText = """
            CREATE TABLE personal_puzzles (
                game_id TEXT NOT NULL REFERENCES chess_saves(id) ON DELETE CASCADE,
                ply INTEGER NOT NULL CHECK (ply > 0),
                profile_id TEXT NOT NULL REFERENCES local_profiles(id) ON DELETE CASCADE,
                data TEXT NOT NULL,
                ease REAL NOT NULL DEFAULT 2.5 CHECK (ease >= 1.3),
                interval_days INTEGER NOT NULL DEFAULT 0 CHECK (interval_days >= 0),
                repetitions INTEGER NOT NULL DEFAULT 0 CHECK (repetitions >= 0),
                due INTEGER NOT NULL,
                revision INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (game_id, ply)
            );
            PRAGMA user_version = 17;
            """;
        command.ExecuteNonQuery();
    }
}
