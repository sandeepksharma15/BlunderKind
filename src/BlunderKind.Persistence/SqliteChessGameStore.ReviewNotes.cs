using BlunderKind.Application;
using Microsoft.Data.Sqlite;

namespace BlunderKind.Persistence;

public sealed partial class SqliteChessGameStore
{
    public Task<IReadOnlyDictionary<int, string>> ReadReviewNotesAsync(Guid profileId, Guid gameId,
        CancellationToken cancellationToken = default)
        => RunAsync<IReadOnlyDictionary<int, string>>(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT n.ply, n.note FROM review_notes AS n JOIN chess_saves AS g ON g.id = n.game_id
                WHERE g.id = $game AND g.profile_id = $profile AND g.finished = 1
                """;
            command.Parameters.AddWithValue("$game", gameId.ToString("D"));
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            using SqliteDataReader rows = command.ExecuteReader();
            Dictionary<int, string> notes = [];
            while (rows.Read())
                notes.Add(rows.GetInt32(0), rows.GetString(1));

            return notes;
        }, cancellationToken);

    public Task<bool> SaveReviewNoteAsync(Guid profileId, Guid gameId, int ply, string? note,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ply);
        note = note?.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(note?.Length ?? 0, GameReview.MaximumNoteLength);
        return RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.Parameters.AddWithValue("$game", gameId.ToString("D"));
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            command.Parameters.AddWithValue("$ply", ply);
            if (string.IsNullOrEmpty(note))
            {
                command.CommandText = """
                    DELETE FROM review_notes WHERE game_id = $game AND ply = $ply
                    AND EXISTS (SELECT 1 FROM chess_saves WHERE id = $game AND profile_id = $profile AND finished = 1)
                    """;
            }
            else
            {
                command.CommandText = """
                    INSERT INTO review_notes (game_id, ply, note)
                    SELECT id, $ply, $note FROM chess_saves
                    WHERE id = $game AND profile_id = $profile AND finished = 1 AND $ply <= json_array_length(data, '$.Moves')
                    ON CONFLICT(game_id, ply) DO UPDATE SET note = excluded.note
                    """;
                command.Parameters.AddWithValue("$note", note);
            }

            return command.ExecuteNonQuery() == 1;
        }, cancellationToken);
    }

    private static void MigrateReviewNotes(SqliteCommand command)
    {
        command.CommandText = """
            CREATE TABLE review_notes (
                game_id TEXT NOT NULL REFERENCES chess_saves(id) ON DELETE CASCADE,
                ply INTEGER NOT NULL CHECK (ply > 0),
                note TEXT NOT NULL,
                PRIMARY KEY (game_id, ply)
            );
            PRAGMA user_version = 18;
            """;
        command.ExecuteNonQuery();
    }
}
