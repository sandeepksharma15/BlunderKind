using System.Text.Json;
using System.Text.Json.Serialization;
using BlunderKind.Application;
using Microsoft.Data.Sqlite;

namespace BlunderKind.Persistence;

public sealed partial class SqliteChessGameStore(string path) : IChessGameStore, IChessDataBackup
{
    #region Fields

    private const int _databaseVersion = 21;
    private const string _defaultProfileId = "00000000-0000-0000-0000-000000000001";
    private readonly string _path = Path.GetFullPath(path);
    private readonly SemaphoreSlim _operations = new(1);

    #endregion

    #region Methods

    public Task<AppearanceSettings?> ReadAppearanceAsync(CancellationToken cancellationToken = default)
        => RunAsync<AppearanceSettings?>(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT a.board_id, a.piece_set_id, a.last_move_indicator, a.gameplay_sounds_muted, a.piece_input, a.animate_piece_moves,
                    COALESCE(b.attack_heatmap, 0), COALESCE(b.hanging_pieces, 0), e.default_engine_id
                FROM appearance_settings AS a
                LEFT JOIN board_aids AS b ON b.id = a.id
                LEFT JOIN engine_preferences AS e ON e.id = a.id
                WHERE a.id = 1
                """;
            using SqliteDataReader reader = command.ExecuteReader();
            return reader.Read()
                ? new AppearanceSettings(reader.GetString(0), reader.GetString(1))
                {
                    LastMoveIndicator = (LastMoveIndicator)reader.GetInt32(2),
                    GameplaySoundsMuted = reader.GetBoolean(3),
                    PieceInput = (PieceInputMode)reader.GetInt32(4),
                    AnimatePieceMoves = reader.GetBoolean(5),
                    ShowAttackHeatmap = reader.GetBoolean(6),
                    ShowHangingPieces = reader.GetBoolean(7),
                    DefaultEngineId = reader.IsDBNull(8) ? null : reader.GetString(8)
                }
                : null;
        }, cancellationToken);

    public Task SaveAppearanceAsync(AppearanceSettings appearance, CancellationToken cancellationToken = default)
        => RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteTransaction transaction = connection.BeginTransaction();
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO appearance_settings
                    (id, board_id, piece_set_id, last_move_indicator, gameplay_sounds_muted, piece_input, animate_piece_moves)
                VALUES (1, $board, $pieces, $lastMove, $muted, $pieceInput, $animateMoves)
                ON CONFLICT(id) DO UPDATE SET board_id = excluded.board_id, piece_set_id = excluded.piece_set_id,
                    last_move_indicator = excluded.last_move_indicator, gameplay_sounds_muted = excluded.gameplay_sounds_muted,
                    piece_input = excluded.piece_input, animate_piece_moves = excluded.animate_piece_moves;
                INSERT INTO board_aids (id, attack_heatmap, hanging_pieces) VALUES (1, $heatmap, $hanging)
                ON CONFLICT(id) DO UPDATE SET attack_heatmap = excluded.attack_heatmap, hanging_pieces = excluded.hanging_pieces;
                INSERT INTO engine_preferences (id, default_engine_id) VALUES (1, $defaultEngine)
                ON CONFLICT(id) DO UPDATE SET default_engine_id = excluded.default_engine_id;
                """;
            command.Parameters.AddWithValue("$board", appearance.BoardId);
            command.Parameters.AddWithValue("$pieces", appearance.PieceSetId);
            command.Parameters.AddWithValue("$lastMove", (int)appearance.LastMoveIndicator);
            command.Parameters.AddWithValue("$muted", appearance.GameplaySoundsMuted);
            command.Parameters.AddWithValue("$pieceInput", (int)appearance.PieceInput);
            command.Parameters.AddWithValue("$animateMoves", appearance.AnimatePieceMoves);
            command.Parameters.AddWithValue("$heatmap", appearance.ShowAttackHeatmap);
            command.Parameters.AddWithValue("$hanging", appearance.ShowHangingPieces);
            command.Parameters.AddWithValue("$defaultEngine", (object?)appearance.DefaultEngineId ?? DBNull.Value);
            int changed = command.ExecuteNonQuery();
            transaction.Commit();
            return changed;
        }, cancellationToken);

    public Task<LocalProfileSelection> ReadProfilesAsync(CancellationToken cancellationToken = default)
        => RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT p.id, p.name, p.id = s.active_profile_id, p.introduction_seen, a.kind, a.png
                FROM local_profiles AS p CROSS JOIN profile_state AS s
                LEFT JOIN profile_avatars AS a ON a.profile_id = p.id
                WHERE s.id = 1 ORDER BY p.name_key, p.id
                """;

            using SqliteDataReader reader = command.ExecuteReader();
            List<LocalProfile> profiles = [];
            LocalProfile? active = null;
            while (reader.Read())
            {
                LocalProfile profile = new(Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetBoolean(3));
                if (!reader.IsDBNull(4))
                {
                    profile = profile with
                    {
                        Avatar = new((ProfileAvatarKind)reader.GetInt32(4), reader.IsDBNull(5) ? null : reader.GetFieldValue<byte[]>(5))
                    };
                }

                profiles.Add(profile);
                if (reader.GetBoolean(2))
                    active = profile;
            }

            return new LocalProfileSelection(active ?? throw new InvalidDataException("The active profile is missing."), profiles);
        }, cancellationToken);

    public Task<LocalProfile> CreateProfileAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        name = name.Trim();
        if (name.Length is 0 or > 40 || name.Any(char.IsControl))
            throw new ArgumentException("Enter a profile name with 1 to 40 characters.", nameof(name));

        return RunAsync(() =>
        {
            LocalProfile profile = new(Guid.NewGuid(), name);
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "INSERT INTO local_profiles (id, name, name_key) VALUES ($id, $name, $key) ON CONFLICT(name_key) DO NOTHING";
            command.Parameters.AddWithValue("$id", profile.Id.ToString("D"));
            command.Parameters.AddWithValue("$name", profile.Name);
            command.Parameters.AddWithValue("$key", profile.Name.ToUpperInvariant());
            if (command.ExecuteNonQuery() != 1)
                throw new ArgumentException("A profile with that name already exists.", nameof(name));

            return profile;
        }, cancellationToken);
    }

    public Task SelectProfileAsync(Guid profileId, CancellationToken cancellationToken = default)
        => RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "UPDATE profile_state SET active_profile_id = $profile WHERE id = 1";
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            return command.ExecuteNonQuery();
        }, cancellationToken);

    public Task SaveProfileAvatarAsync(Guid profileId, ProfileAvatar avatar, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(avatar.Kind) || (avatar.Kind == ProfileAvatarKind.Imported
            ? avatar.Png is not { Length: > 0 and <= ProfileAvatar.MaximumPngSize } : avatar.Png is not null))
        {
            throw new ArgumentException("Choose a built-in avatar or a cropped profile image.", nameof(avatar));
        }

        return RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO profile_avatars (profile_id, kind, png) VALUES ($id, $kind, $png)
                ON CONFLICT(profile_id) DO UPDATE SET kind = excluded.kind, png = excluded.png
                """;
            command.Parameters.AddWithValue("$id", profileId.ToString("D"));
            command.Parameters.AddWithValue("$kind", (int)avatar.Kind);
            command.Parameters.AddWithValue("$png", (object?)avatar.Png ?? DBNull.Value);
            return command.ExecuteNonQuery();
        }, cancellationToken);
    }

    public Task MarkIntroductionSeenAsync(Guid profileId, CancellationToken cancellationToken = default)
        => RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "UPDATE local_profiles SET introduction_seen = 1 WHERE id = $profile";
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            if (command.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("The local profile no longer exists.");

            return true;
        }, cancellationToken);

    public Task<IReadOnlyList<ChessGameSave>> ReadUnfinishedAsync(Guid profileId, CancellationToken cancellationToken = default)
        => ReadGamesAsync(profileId, finished: false, cancellationToken);

    public Task<IReadOnlyList<ChessGameSave>> ReadCompletedAsync(Guid profileId, CancellationToken cancellationToken = default)
        => ReadGamesAsync(profileId, finished: true, cancellationToken);

    private Task<IReadOnlyList<ChessGameSave>> ReadGamesAsync(Guid profileId, bool finished, CancellationToken cancellationToken)
        => RunAsync<IReadOnlyList<ChessGameSave>>(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                SELECT data FROM chess_saves
                WHERE profile_id = $profile AND finished = $finished ORDER BY updated DESC, id DESC
                """;
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            command.Parameters.AddWithValue("$finished", finished);
            using SqliteDataReader reader = command.ExecuteReader();
            List<ChessGameSave> games = [];
            while (reader.Read())
            {
                ChessGameSave? game = JsonSerializer.Deserialize(reader.GetString(0), GameSaveJsonContext.Default.ChessGameSave);
                if (game is not null)
                    games.Add(game);
            }

            return games;
        }, cancellationToken);

    public Task SaveAsync(Guid profileId, ChessGameSave game, CancellationToken cancellationToken = default)
        => RunAsync(() =>
        {
            using SqliteConnection connection = Open();
            using SqliteTransaction transaction = connection.BeginTransaction();
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO chess_saves (id, profile_id, updated, finished, data)
                    VALUES ($id, $profile, $updated, $finished, $data)
                ON CONFLICT(id) DO UPDATE SET updated = excluded.updated, finished = excluded.finished, data = excluded.data
                WHERE chess_saves.profile_id = excluded.profile_id
                """;
            command.Parameters.AddWithValue("$id", game.Id.ToString("D"));
            command.Parameters.AddWithValue("$profile", profileId.ToString("D"));
            command.Parameters.AddWithValue("$updated", game.UpdatedAt.UtcTicks);
            command.Parameters.AddWithValue("$finished", game.Outcome is not null);
            command.Parameters.AddWithValue("$data", JsonSerializer.Serialize(game, GameSaveJsonContext.Default.ChessGameSave));
            if (command.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("The saved game belongs to another profile.");

            if (LocalRating.Score(game) is int halfPoints)
                SaveRatingResult(command, game, halfPoints);

            transaction.Commit();
            return true;
        }, cancellationToken);

    private async Task<T> RunAsync<T>(Func<T> operation, CancellationToken cancellationToken)
    {
        await _operations.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Microsoft.Data.Sqlite executes its I/O synchronously, including its async methods.
            return await Task.Run(operation, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _operations.Release();
        }
    }

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        SqliteConnectionStringBuilder settings = new() { DataSource = _path, ForeignKeys = true };
        SqliteConnection connection = new(settings.ToString());
        try
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version";
            long version = (long)command.ExecuteScalar()!;
            if (version == _databaseVersion)
                return connection;
            if (version is < 0 or > _databaseVersion)
                throw new InvalidDataException($"Unsupported game database version {version}.");

            Migrate(connection);
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static void Migrate(SqliteConnection connection)
    {
        using SqliteTransaction transaction = connection.BeginTransaction();
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version";
        long version = (long)command.ExecuteScalar()!;
        if (version is 0 or 1)
        {
            MigrateProfiles(command);
            version = 2;
        }

        if (version == 2)
        {
            command.CommandText = """
                CREATE TABLE appearance_settings (
                    id INTEGER PRIMARY KEY CHECK (id = 1), board_id TEXT NOT NULL, piece_set_id TEXT NOT NULL
                );
                PRAGMA user_version = 3;
                """;
            command.ExecuteNonQuery();
            version = 3;
        }

        if (version == 3)
        {
            command.CommandText = """
                ALTER TABLE local_profiles ADD COLUMN introduction_seen INTEGER NOT NULL DEFAULT 0 CHECK (introduction_seen IN (0, 1));
                UPDATE local_profiles SET introduction_seen = 1
                WHERE EXISTS (SELECT 1 FROM chess_saves WHERE profile_id = local_profiles.id);
                PRAGMA user_version = 4;
                """;
            command.ExecuteNonQuery();
            version = 4;
        }
        if (version == 4)
        {
            MigrateReviews(command);
            version = 5;
        }
        if (version == 5)
        {
            MigrateAnalysisLibrary(command);
            version = 6;
        }

        if (version == 6)
        {
            command.CommandText = """
                ALTER TABLE appearance_settings ADD COLUMN last_move_indicator INTEGER NOT NULL DEFAULT 0
                    CHECK (last_move_indicator BETWEEN 0 AND 3);
                PRAGMA user_version = 7;
                """;
            command.ExecuteNonQuery();
            version = 7;
        }

        if (version == 7)
        {
            command.CommandText = """
                ALTER TABLE appearance_settings ADD COLUMN gameplay_sounds_muted INTEGER NOT NULL DEFAULT 0
                    CHECK (gameplay_sounds_muted IN (0, 1));
                PRAGMA user_version = 8;
                """;
            command.ExecuteNonQuery();
            version = 8;
        }

        if (version == 8)
        {
            command.CommandText = """
                ALTER TABLE appearance_settings ADD COLUMN piece_input INTEGER NOT NULL DEFAULT 0
                    CHECK (piece_input BETWEEN 0 AND 2);
                ALTER TABLE appearance_settings ADD COLUMN animate_piece_moves INTEGER NOT NULL DEFAULT 0
                    CHECK (animate_piece_moves IN (0, 1));
                PRAGMA user_version = 9;
                """;
            command.ExecuteNonQuery();
            version = 9;
        }

        if (version == 9)
        {
            command.CommandText = """
                CREATE TABLE profile_avatars (
                    profile_id TEXT PRIMARY KEY REFERENCES local_profiles(id) ON DELETE CASCADE,
                    kind INTEGER NOT NULL CHECK (kind BETWEEN 0 AND 4),
                    png BLOB,
                    CHECK ((kind = 4 AND png IS NOT NULL AND length(png) BETWEEN 1 AND 131072)
                        OR (kind <> 4 AND png IS NULL))
                );
                PRAGMA user_version = 10;
                """;
            command.ExecuteNonQuery();
            version = 10;
        }

        if (version == 10)
        {
            MigrateRepertoire(command);
            version = 11;
        }

        if (version == 11)
        {
            MigrateRepertoireReviews(command);
            version = 12;
        }

        if (version == 12)
        {
            MigrateLessonProgress(command);
            version = 13;
        }

        if (version == 13)
        {
            MigrateCustomOpponents(command);
            version = 14;
        }

        if (version == 14)
        {
            MigrateLocalRating(command);
            version = 15;
        }

        if (version == 15)
        {
            MigrateRatingPools(command);
            version = 16;
        }

        if (version == 16)
        {
            MigratePersonalPuzzles(command);
            version = 17;
        }

        if (version == 17)
        {
            MigrateReviewNotes(command);
            version = 18;
        }

        if (version == 18)
        {
            command.CommandText = """
                CREATE TABLE board_aids (
                    id INTEGER PRIMARY KEY CHECK (id = 1) REFERENCES appearance_settings(id) ON DELETE CASCADE,
                    attack_heatmap INTEGER NOT NULL CHECK (attack_heatmap IN (0, 1)),
                    hanging_pieces INTEGER NOT NULL CHECK (hanging_pieces IN (0, 1))
                );
                PRAGMA user_version = 19;
                """;
            command.ExecuteNonQuery();
            version = 19;
        }

        if (version == 19)
        {
            MigrateRepertoireReviewStats(command);
            version = 20;
        }

        if (version == 20)
        {
            command.CommandText = """
                CREATE TABLE engine_preferences (
                    id INTEGER PRIMARY KEY CHECK (id = 1) REFERENCES appearance_settings(id) ON DELETE CASCADE,
                    default_engine_id TEXT
                );
                PRAGMA user_version = 21;
                """;
            command.ExecuteNonQuery();
            version = 21;
        }

        if (version != _databaseVersion)
            throw new InvalidDataException($"Unsupported game database version {version}.");

        transaction.Commit();
    }

    private static void MigrateProfiles(SqliteCommand command)
    {
        // Version 0 can also contain the original unscoped saves.
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS chess_saves (
                id TEXT PRIMARY KEY, updated INTEGER NOT NULL, finished INTEGER NOT NULL, data TEXT NOT NULL
            );
            CREATE TABLE local_profiles (
                id TEXT PRIMARY KEY, name TEXT NOT NULL, name_key TEXT NOT NULL UNIQUE
            );
            INSERT INTO local_profiles (id, name, name_key) VALUES ($defaultProfile, 'Player', 'PLAYER');
            CREATE TABLE profile_state (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                active_profile_id TEXT NOT NULL REFERENCES local_profiles(id)
            );
            INSERT INTO profile_state (id, active_profile_id) VALUES (1, $defaultProfile);
            CREATE TABLE chess_saves_v2 (
                id TEXT PRIMARY KEY, profile_id TEXT NOT NULL REFERENCES local_profiles(id),
                updated INTEGER NOT NULL, finished INTEGER NOT NULL, data TEXT NOT NULL
            );
            INSERT INTO chess_saves_v2 (id, profile_id, updated, finished, data)
                SELECT id, $defaultProfile, updated, finished, data FROM chess_saves;
            DROP TABLE chess_saves;
            ALTER TABLE chess_saves_v2 RENAME TO chess_saves;
            CREATE INDEX chess_saves_profile_updated ON chess_saves(profile_id, finished, updated DESC);
            PRAGMA user_version = 2;
            """;
        command.Parameters.AddWithValue("$defaultProfile", _defaultProfileId);
        command.ExecuteNonQuery();
        command.Parameters.Clear();
    }

    #endregion
}

[JsonSerializable(typeof(ChessGameSave))]
[JsonSerializable(typeof(GameReview))]
[JsonSerializable(typeof(SavedPractice))]
[JsonSerializable(typeof(PersonalPuzzle))]
[JsonSerializable(typeof(StockfishOpponent))]
internal sealed partial class GameSaveJsonContext : JsonSerializerContext
{
}
