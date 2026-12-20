using System.Globalization;
using System.Text.Json;
using BlunderKind.Application;
using Microsoft.Data.Sqlite;
using Xunit;

namespace BlunderKind.Persistence.Tests;

public sealed class LocalProfileTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"blunderkind-profile-test-{Guid.NewGuid():N}.db");

    [Fact]
    public async Task Profiles_SwitchAndReopen_KeepUnfinishedSavesSeparate()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        SqliteChessGameStore store = new(_path);
        LocalProfile first = await store.CreateProfileAsync("Alice", cancellation);
        LocalProfile second = await store.CreateProfileAsync("Bob", cancellation);
        ChessGameSave aliceGame = CreateSave("e2e4");
        ChessGameSave bobGame = CreateSave("d2d4");

        await store.SaveAsync(first.Id, aliceGame, cancellation);
        await store.SaveAsync(second.Id, bobGame, cancellation);
        await store.SelectProfileAsync(second.Id, cancellation);
        SqliteChessGameStore reopened = new(_path);

        Assert.Equal(second, (await reopened.ReadProfilesAsync(cancellation)).Active);
        Assert.Equal(bobGame.Moves, Assert.Single(await reopened.ReadUnfinishedAsync(second.Id, cancellation)).Moves);
        Assert.Equal(aliceGame.Moves, Assert.Single(await reopened.ReadUnfinishedAsync(first.Id, cancellation)).Moves);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => reopened.SaveAsync(second.Id, aliceGame, cancellation));
        await reopened.SelectProfileAsync(first.Id, cancellation);
        Assert.Equal(first, (await new SqliteChessGameStore(_path).ReadProfilesAsync(cancellation)).Active);
    }

    [Fact]
    public async Task LessonProgress_ReopenAndRevisit_RemainsPerProfileAndPreservesCompletion()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        SqliteChessGameStore store = new(_path);
        LocalProfile player = (await store.ReadProfilesAsync(cancellation)).Active;
        LocalProfile other = await store.CreateProfileAsync("Another player", cancellation);
        LessonProgress first = new("FirstChessLessons", "Board", 2, true);
        LessonProgress second = new("FirstChessLessons", "King", 1, false);

        await store.SaveLessonProgressAsync(player.Id, first, cancellation);
        await store.SaveLessonProgressAsync(player.Id, second, cancellation);
        await store.SaveLessonProgressAsync(player.Id, first with { NextExercise = 0, Completed = false }, cancellation);
        SqliteChessGameStore reopened = new(_path);

        Assert.Equal([first, second], await reopened.ReadLessonProgressAsync(player.Id, cancellation));
        Assert.Empty(await reopened.ReadLessonProgressAsync(other.Id, cancellation));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ReadProfilesAsync_PreProfileDatabase_AssignsLegacySavesToPlayer(int version)
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        ChessGameSave saved = CreateSave("g1f3");
        using (SqliteConnection connection = new($"Data Source={_path}"))
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = string.Create(CultureInfo.InvariantCulture, $"""
                CREATE TABLE chess_saves (
                    id TEXT PRIMARY KEY, updated INTEGER NOT NULL, finished INTEGER NOT NULL, data TEXT NOT NULL
                );
                INSERT INTO chess_saves VALUES ($id, $updated, 0, $data);
                PRAGMA user_version = {version};
                """);
            command.Parameters.AddWithValue("$id", saved.Id.ToString("D"));
            command.Parameters.AddWithValue("$updated", saved.UpdatedAt.UtcTicks);
            command.Parameters.AddWithValue("$data", JsonSerializer.Serialize(new
            {
                saved.Id,
                saved.UpdatedAt,
                Settings = new { saved.Settings.TimeControl, ComputerOpponent = true },
                saved.Moves,
                saved.Clock,
                saved.Outcome,
                saved.Flipped
            }));
            command.ExecuteNonQuery();
        }

        SqliteChessGameStore store = new(_path);
        LocalProfileSelection selection = await store.ReadProfilesAsync(cancellation);

        Assert.Equal("Player", selection.Active.Name);
        Assert.True(selection.Active.IntroductionSeen);
        Assert.Equal(ProfileAvatarKind.Default, selection.Active.Avatar.Kind);
        Assert.Single(selection.Profiles);
        ChessGameSave migrated = Assert.Single(await store.ReadUnfinishedAsync(selection.Active.Id, cancellation));
        Assert.Equal(saved.Id, migrated.Id);
        Assert.Equal(saved.Moves, migrated.Moves);
        Assert.Equal(saved.Clock, migrated.Clock);
        Assert.Equal(BlunderKind.Domain.ChessColor.White, migrated.Settings.PlayerColor);
        LocalProfile second = await store.CreateProfileAsync("Visitor", cancellation);
        Assert.Empty(await store.ReadUnfinishedAsync(second.Id, cancellation));
    }

    [Fact]
    public async Task CreateProfileAsync_DuplicateName_IgnoresCaseAndOuterWhitespace()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        SqliteChessGameStore store = new(_path);
        LocalProfile created = await store.CreateProfileAsync(" Alice ", cancellation);

        Assert.Equal("Alice", created.Name);
        await Assert.ThrowsAsync<ArgumentException>(() => store.CreateProfileAsync("alice", cancellation));
    }

    [Fact]
    public async Task Appearance_VersionTwoDatabase_PreservesSavesAndReopensBothChoices()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        SqliteChessGameStore store = new(_path);
        LocalProfile player = (await store.ReadProfilesAsync(cancellation)).Active;
        ChessGameSave saved = CreateSave("e2e4");
        await store.SaveAsync(player.Id, saved, cancellation);

        using (SqliteConnection connection = new($"Data Source={_path}"))
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                DROP TABLE local_rating_results;
                DROP TABLE custom_opponents;
                DROP TABLE lesson_progress;
                DROP TABLE repertoire_reviews;
                DROP TABLE analysis_studies;
                DROP TABLE profile_avatars;
                DROP TABLE saved_practice;
                DROP TABLE game_reviews;
                DROP TABLE engine_preferences;
                DROP TABLE appearance_settings;
                ALTER TABLE local_profiles DROP COLUMN introduction_seen;
                DROP TABLE repertoire_review_stats;
                DROP TABLE board_aids;
                DROP TABLE review_notes;
                DROP TABLE personal_puzzles;
                PRAGMA user_version = 2;
                """;
            command.ExecuteNonQuery();
        }

        SqliteChessGameStore migrated = new(_path);
        Assert.Null(await migrated.ReadAppearanceAsync(cancellation));
        Assert.Equal(saved.Id, Assert.Single(await migrated.ReadUnfinishedAsync(player.Id, cancellation)).Id);
        AppearanceSettings first = new("sapphire", "tournament-staunton");
        await migrated.SaveAppearanceAsync(first, cancellation);
        SqliteChessGameStore reopened = new(_path);
        Assert.Equal(first, await reopened.ReadAppearanceAsync(cancellation));

        AppearanceSettings second = first with { PieceSetId = "classic-2d" };
        await reopened.SaveAppearanceAsync(second, cancellation);
        Assert.Equal(second, await new SqliteChessGameStore(_path).ReadAppearanceAsync(cancellation));
    }

    [Fact]
    public async Task Appearance_VersionSixDatabase_KeepsThemesAndPersistsLastMoveIndicator()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        SqliteChessGameStore store = new(_path);
        AppearanceSettings original = new("sapphire", "tournament-staunton");
        using (SqliteConnection connection = new($"Data Source={_path}"))
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE appearance_settings (
                    id INTEGER PRIMARY KEY CHECK (id = 1), board_id TEXT NOT NULL, piece_set_id TEXT NOT NULL
                );
                INSERT INTO appearance_settings VALUES (1, $board, $pieces);
                CREATE TABLE local_profiles (
                    id TEXT PRIMARY KEY, name TEXT NOT NULL, name_key TEXT NOT NULL UNIQUE,
                    introduction_seen INTEGER NOT NULL DEFAULT 0
                );
                CREATE TABLE analysis_studies (
                    id TEXT PRIMARY KEY, profile_id TEXT NOT NULL REFERENCES local_profiles(id) ON DELETE CASCADE,
                    name TEXT NOT NULL, pgn TEXT NOT NULL, updated INTEGER NOT NULL
                );
                PRAGMA user_version = 6;
                """;
            command.Parameters.AddWithValue("$board", original.BoardId);
            command.Parameters.AddWithValue("$pieces", original.PieceSetId);
            command.ExecuteNonQuery();
        }

        Assert.Equal(original, await store.ReadAppearanceAsync(cancellation));
        AppearanceSettings updated = original with
        {
            LastMoveIndicator = LastMoveIndicator.Circles,
            GameplaySoundsMuted = true,
            PieceInput = PieceInputMode.DragOnly,
            AnimatePieceMoves = true
        };
        await store.SaveAppearanceAsync(updated, cancellation);

        Assert.Equal(updated, await new SqliteChessGameStore(_path).ReadAppearanceAsync(cancellation));
    }

    [Fact]
    public async Task Introduction_DismissedForOneProfile_ReopensIndependently()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        SqliteChessGameStore store = new(_path);
        LocalProfile player = (await store.ReadProfilesAsync(cancellation)).Active;
        LocalProfile visitor = await store.CreateProfileAsync("Visitor", cancellation);

        Assert.False(player.IntroductionSeen);
        await store.MarkIntroductionSeenAsync(player.Id, cancellation);
        await store.MarkIntroductionSeenAsync(player.Id, cancellation);
        await store.SelectProfileAsync(visitor.Id, cancellation);

        LocalProfileSelection reopened = await new SqliteChessGameStore(_path).ReadProfilesAsync(cancellation);
        Assert.False(reopened.Active.IntroductionSeen);
        Assert.True(Assert.Single(reopened.Profiles, profile => profile.Id == player.Id).IntroductionSeen);
    }

    [Fact]
    public async Task SaveProfileAvatarAsync_TwoProfiles_ReopensEachAvatarAndAllowsReset()
    {
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        SqliteChessGameStore store = new(_path);
        LocalProfile player = (await store.ReadProfilesAsync(cancellation)).Active;
        LocalProfile visitor = await store.CreateProfileAsync("Visitor", cancellation);
        byte[] photo = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aX1sAAAAASUVORK5CYII=");

        await store.SaveProfileAvatarAsync(player.Id, new(ProfileAvatarKind.Knight), cancellation);
        await store.SaveProfileAvatarAsync(visitor.Id, new(ProfileAvatarKind.Imported, photo), cancellation);
        await store.SelectProfileAsync(visitor.Id, cancellation);

        SqliteChessGameStore reopened = new(_path);
        LocalProfileSelection selection = await reopened.ReadProfilesAsync(cancellation);
        Assert.Equal(ProfileAvatarKind.Imported, selection.Active.Avatar.Kind);
        Assert.Equal(photo, selection.Active.Avatar.Png);
        Assert.Equal(new ProfileAvatar(ProfileAvatarKind.Knight),
            Assert.Single(selection.Profiles, profile => profile.Id == player.Id).Avatar);

        await reopened.SaveProfileAvatarAsync(visitor.Id, new(ProfileAvatarKind.Default), cancellation);
        Assert.Equal(new ProfileAvatar(ProfileAvatarKind.Default), (await store.ReadProfilesAsync(cancellation)).Active.Avatar);
    }

    public void Dispose()
    {
        foreach (bool foreignKeys in new[] { false, true })
        {
            SqliteConnectionStringBuilder settings = new() { DataSource = _path };
            if (foreignKeys)
                settings.ForeignKeys = true;
            using SqliteConnection pooled = new(settings.ToString());
            SqliteConnection.ClearPool(pooled);
        }

        File.Delete(_path);
    }

    private static ChessGameSave CreateSave(string move)
        => new(Guid.NewGuid(), DateTimeOffset.UtcNow, new(ChessTimeControl.Rapid, false), [move],
            new(TimeSpan.FromMinutes(9), TimeSpan.FromMinutes(10), TimeSpan.Zero), null, false);
}
