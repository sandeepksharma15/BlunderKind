namespace BlunderKind.Application;

public sealed record SparringPosition(string NameKey, string Fen)
{
    public static IReadOnlyList<SparringPosition> All { get; } =
    [
        new("SparringQueenEndgame", "7k/8/8/8/8/8/4Q3/4K3 w - - 0 1"),
        new("SparringLucena", "2K5/k1P5/8/8/8/8/r7/3R4 w - - 0 1"),
        new("SparringPhilidor", "8/4k3/r7/4K3/4P3/8/8/7R b - - 0 1")
    ];
}
