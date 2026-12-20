using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlunderKind.Application;

public enum OpponentStyle
{
    Blunderer,
    Opportunist,
    Gambler,
    Solid,
    Tactician,
    Strategist
}

public sealed record StockfishOpponent(string Id, string Name, string Difficulty, OpponentStyle Style, int Depth,
    int CandidateCount, int ScoreTolerance, int Variation, int? LegacySkillLevel = null, string SuggestedElo = "")
{
    public const int CurrentVersion = 1;

    public int EstimatedElo { get; init; }
    public string? PortraitId { get; init; }

    public string Description => $"{Difficulty} · {Style}";

    public static IReadOnlyList<StockfishOpponent> All { get; } = ReadRoster();

    private static IReadOnlyList<StockfishOpponent> ReadRoster()
    {
        const string resource = "BlunderKind.Application.StockfishOpponents.json";
        using Stream stream = typeof(StockfishOpponent).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException("The Stockfish opponent roster is missing.");
        StockfishOpponent[] roster = JsonSerializer.Deserialize(stream, StockfishRosterJsonContext.Default.StockfishOpponentArray)
            ?? throw new InvalidDataException("The Stockfish opponent roster is empty.");
        if (roster.Length == 0 || roster.Select(opponent => opponent.Id).Distinct(StringComparer.Ordinal).Count() != roster.Length)
            throw new InvalidDataException("The Stockfish opponent roster must contain unique opponents.");

        return Array.AsReadOnly(roster);
    }

    public static StockfishOpponent? Find(string? id) => All.FirstOrDefault(opponent => opponent.Id == id);

    public override string ToString() => Name;
}


[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(StockfishOpponent[]))]
internal sealed partial class StockfishRosterJsonContext : JsonSerializerContext;
