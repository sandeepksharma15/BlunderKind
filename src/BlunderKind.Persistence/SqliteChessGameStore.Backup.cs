using Microsoft.Data.Sqlite;

namespace BlunderKind.Persistence;

public sealed partial class SqliteChessGameStore
{
    public async Task WriteBackupAsync(Stream destination, CancellationToken cancellationToken = default)
    {
        using TemporaryBackup backup = new(_path);
        await RunAsync(() =>
        {
            using SqliteConnection source = Open();
            using SqliteConnection snapshot = backup.Open(SqliteOpenMode.ReadWriteCreate);
            source.BackupDatabase(snapshot);
            return true;
        }, cancellationToken).ConfigureAwait(false);

        await using FileStream file = File.OpenRead(backup.FilePath);
        await file.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
        if (destination.CanSeek)
            destination.SetLength(destination.Position);
    }

    public async Task RestoreBackupAsync(Stream source, CancellationToken cancellationToken = default)
    {
        using TemporaryBackup backup = new(_path);
        await using (FileStream file = File.Create(backup.FilePath))
            await source.CopyToAsync(file, cancellationToken).ConfigureAwait(false);

        await RunAsync(() =>
        {
            using SqliteConnection snapshot = backup.Open(SqliteOpenMode.ReadWrite);
            using SqliteConnection destination = Open();
            ValidateBackup(snapshot, destination);
            cancellationToken.ThrowIfCancellationRequested();
            snapshot.BackupDatabase(destination);
            return true;
        }, cancellationToken).ConfigureAwait(false);
    }

    private static void ValidateBackup(SqliteConnection snapshot, SqliteConnection destination)
    {
        using SqliteCommand command = snapshot.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        long version = (long)command.ExecuteScalar()!;
        if (version is >= 12 and < _databaseVersion)
        {
            if (!ReadSchema(snapshot).SequenceEqual(ReadSchema(destination).Where(entry => (version >= 15 || entry.Name != "local_rating_results")
                && (version >= 14 || entry.Name != "custom_opponents")
                && (version != 12 || entry.Name != "lesson_progress")
                && (version >= 17 || entry.Name != "personal_puzzles")
                && (version >= 18 || entry.Name != "review_notes")
                && (version >= 19 || entry.Name != "board_aids")
                && (version >= 20 || entry.Name != "repertoire_review_stats")
                && entry.Name != "engine_preferences")
                .Select(entry => version <= 15 && entry.Name == "local_rating_results"
                    ? (entry.Type, entry.Name, entry.TableName, _ratingSchemaV15.ReplaceLineEndings("\n")) : entry)))
                throw new InvalidDataException("Choose a backup created by BlunderKind.");

            Migrate(snapshot);
        }
        else if (version != _databaseVersion)
            throw new InvalidDataException("This backup format is incompatible with this version of BlunderKind.");

        if (!ReadSchema(snapshot).SequenceEqual(ReadSchema(destination)))
            throw new InvalidDataException("Choose a backup created by BlunderKind.");

        command.CommandText = "PRAGMA integrity_check(1)";
        if (!Equals(command.ExecuteScalar(), "ok"))
            throw new InvalidDataException("The backup is damaged.");

        command.CommandText = "PRAGMA foreign_key_check";
        using (SqliteDataReader violations = command.ExecuteReader())
        {
            if (violations.Read())
                throw new InvalidDataException("The backup has missing profile or game data.");
        }

        command.CommandText = """
            SELECT id, id = (SELECT active_profile_id FROM profile_state WHERE id = 1)
            FROM local_profiles
            """;
        using SqliteDataReader profiles = command.ExecuteReader();
        bool hasActiveProfile = false;
        while (profiles.Read())
        {
            if (!Guid.TryParse(profiles.GetString(0), out _))
                throw new InvalidDataException("The backup has an invalid profile.");

            hasActiveProfile |= !profiles.IsDBNull(1) && profiles.GetBoolean(1);
        }

        if (!hasActiveProfile)
            throw new InvalidDataException("The backup has no active profile.");
    }

    private static List<(string Type, string Name, string TableName, string Sql)> ReadSchema(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT type, name, tbl_name, sql FROM sqlite_schema
            WHERE name NOT GLOB 'sqlite_*' AND sql IS NOT NULL ORDER BY type, name
            """;
        using SqliteDataReader reader = command.ExecuteReader();
        List<(string, string, string, string)> statements = [];
        while (reader.Read())
            statements.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3).ReplaceLineEndings("\n")));

        return statements;
    }

    private sealed class TemporaryBackup : IDisposable
    {
        private readonly DirectoryInfo _directory;

        public TemporaryBackup(string databasePath)
        {
            string directory = Path.GetDirectoryName(databasePath)!;
            _directory = Directory.CreateDirectory(Path.Combine(directory, $".backup-{Guid.NewGuid():N}"));
            FilePath = Path.Combine(_directory.FullName, "backup.db");
        }

        public string FilePath { get; }

        public SqliteConnection Open(SqliteOpenMode mode)
        {
            SqliteConnectionStringBuilder settings = new() { DataSource = FilePath, Mode = mode, Pooling = false };
            SqliteConnection connection = new(settings.ToString());
            try
            {
                connection.Open();
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "PRAGMA trusted_schema = OFF";
                command.ExecuteNonQuery();
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        public void Dispose() => _directory.Delete(recursive: true);
    }
}
