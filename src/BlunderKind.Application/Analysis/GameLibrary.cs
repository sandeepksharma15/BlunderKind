using System.Globalization;
using BlunderKind.Domain;

namespace BlunderKind.Application;

public enum GameLibraryResult
{
    Unknown,
    WhiteWon,
    BlackWon,
    Draw
}

public sealed record GameLibraryMetadata(DateOnly? Date, GameLibraryResult Result, string SearchText, bool? Reviewed)
{
    public static GameLibraryMetadata FromPgn(string name, IReadOnlyDictionary<string, string> tags)
    {
        DateOnly? date = DateOnly.TryParseExact(tags.GetValueOrDefault("Date"), "yyyy.MM.dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed) ? parsed : null;
        GameLibraryResult result = tags.GetValueOrDefault("Result") switch
        {
            "1-0" => GameLibraryResult.WhiteWon,
            "0-1" => GameLibraryResult.BlackWon,
            "1/2-1/2" => GameLibraryResult.Draw,
            _ => GameLibraryResult.Unknown
        };
        return new(date, result, string.Join(' ', tags.Select(tag => $"{tag.Key} {tag.Value}").Prepend(name)), null);
    }

    public static GameLibraryMetadata FromGame(ChessGameSave game, string display, bool reviewed)
    {
        GameLibraryResult result = game.Outcome?.Winner switch
        {
            ChessColor.White => GameLibraryResult.WhiteWon,
            ChessColor.Black => GameLibraryResult.BlackWon,
            _ => game.Outcome is not null ? GameLibraryResult.Draw : GameLibraryResult.Unknown
        };
        return new(DateOnly.FromDateTime(game.UpdatedAt.LocalDateTime), result, display, reviewed);
    }
}

public sealed record GameLibraryFilter(string Query, DateOnly? From, DateOnly? To, GameLibraryResult? Result, bool? Reviewed)
{
    public bool Matches(GameLibraryMetadata game)
        => (Query.Length == 0 || game.SearchText.Contains(Query, StringComparison.CurrentCultureIgnoreCase))
            && (From is null || game.Date >= From) && (To is null || game.Date <= To)
            && (Result is null || Result == game.Result) && (Reviewed is null || Reviewed == game.Reviewed);
}

public sealed record GameLibraryStudy(AnalysisStudyEntry Study, GameLibraryMetadata Metadata);

public sealed record AnalysisStudyImport(AnalysisStudyEntry Entry, string Pgn);
