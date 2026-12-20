using System.Globalization;
using BlunderKind.Application;

namespace BlunderKind.Engine;

internal sealed class UciCandidates(int? targetDepth = null, bool latestIterationOnly = false)
{
    private readonly SortedDictionary<int, ComputerMoveCandidate> _moves = [];
    private int _depth;

    public IReadOnlyList<ComputerMoveCandidate> Moves => [.. _moves.Values];

    public void Read(string line)
    {
        string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 4 || parts[1] != "depth" || Parse(parts[2]) is not { } depth
            || (targetDepth.HasValue && depth != targetDepth))
            return;

        int rankIndex = Array.IndexOf(parts, "multipv");
        int scoreIndex = Array.IndexOf(parts, "score");
        int pvIndex = Array.IndexOf(parts, "pv");
        if (rankIndex < 0 || rankIndex + 1 >= parts.Length || scoreIndex < 0 || pvIndex < scoreIndex + 3 || pvIndex + 1 >= parts.Length
            || Array.IndexOf(parts, "upperbound") >= 0 || Array.IndexOf(parts, "lowerbound") >= 0
            || Parse(parts[rankIndex + 1]) is not { } rank || Parse(parts[scoreIndex + 2]) is not { } score)
            return;

        if (latestIterationOnly && depth != _depth)
        {
            _moves.Clear();
            _depth = depth;
        }

        string move = parts[pvIndex + 1];
        string[] continuation = parts[(pvIndex + 1)..];
        if (parts[scoreIndex + 1] == "cp")
            _moves[rank] = new(move, score, null, continuation);
        else if (parts[scoreIndex + 1] == "mate")
            _moves[rank] = new(move, 0, score, continuation);
    }

    private static int? Parse(string value)
        => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : null;
}