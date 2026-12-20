using BlunderKind.Application;
using BlunderKind.Domain;

namespace BlunderKind.Intelligence;

public static class PersonalityMoveSelector
{
    public static string Choose(StockfishOpponent opponent, ComputerMoveCandidates search, IReadOnlyList<char> pieces,
        IReadOnlyList<ChessMove> legalMoves, Random random, Func<string, bool>? givesCheck = null)
    {
        ComputerMoveCandidate? best = search.Candidates.FirstOrDefault(candidate => candidate.Move == search.BestMove);
        if (best is null || best.MateIn.HasValue)
            return search.BestMove;

        int checkBonus = opponent.Style switch
        {
            OpponentStyle.Gambler => 28,
            OpponentStyle.Opportunist => 18,
            OpponentStyle.Tactician => 34,
            _ => 0
        };
        string selected = search.BestMove;
        int highest = int.MinValue;
        foreach (ComputerMoveCandidate candidate in search.Candidates)
        {
            if (candidate.MateIn.HasValue || best.Centipawns - candidate.Centipawns > opponent.ScoreTolerance
                || !legalMoves.Any(move => move.Uci == candidate.Move))
                continue;

            int score = candidate.Centipawns + StyleBonus(opponent.Style, candidate.Move, pieces)
                + random.Next(opponent.Variation);
            if (checkBonus > 0 && givesCheck?.Invoke(candidate.Move) == true)
                score += checkBonus;
            if (score > highest)
            {
                highest = score;
                selected = candidate.Move;
            }
        }

        return selected;
    }

    private static int StyleBonus(OpponentStyle style, string move, IReadOnlyList<char> pieces)
    {
        int fromRank = move[1] - '1';
        int toRank = move[3] - '1';
        int fromFile = move[0] - 'a';
        int toFile = move[2] - 'a';
        char piece = pieces[(7 - fromRank) * 8 + fromFile];
        char target = pieces[(7 - toRank) * 8 + toFile];
        char kind = char.ToUpperInvariant(piece);
        bool white = char.IsUpper(piece);
        int homeRank = white ? 0 : 7;
        int advance = white ? toRank - fromRank : fromRank - toRank;
        bool castlesOntoRook = kind == 'K' && target == (white ? 'R' : 'r');
        bool castling = kind == 'K' && (castlesOntoRook || Math.Abs(fromFile - toFile) == 2);
        if (castlesOntoRook)
        {
            toFile = toFile > fromFile ? 6 : 2;
            target = '\0';
        }

        bool development = (kind is 'N' or 'B') && fromRank == homeRank;
        int centerGain = Center(toFile, toRank) - Center(fromFile, fromRank);
        int victim = kind == 'P' && fromFile != toFile && target == '\0' ? 1 : Material(target);

        return style switch
        {
            OpponentStyle.Blunderer => victim > 0 ? 22 : 0,
            OpponentStyle.Opportunist => victim * 32,
            OpponentStyle.Gambler => 14 * Math.Max(0, advance) + 10 * Math.Max(0, centerGain) + 12 * victim,
            OpponentStyle.Solid => (castling ? 55 : 0) + (development ? 28 : 0)
                - (kind == 'Q' && fromRank == homeRank ? 16 : 0),
            OpponentStyle.Tactician => (victim > 0 ? 18 + 3 * (victim - Material(piece)) : 0) + (move.Length == 5 ? 24 : 0),
            OpponentStyle.Strategist => 6 * centerGain + (kind == 'R' && IsOpenFile(pieces, toFile) ? 16 : 0),
            _ => 0
        };
    }

    private static int Center(int file, int rank) => 7 - (Math.Abs(2 * file - 7) + Math.Abs(2 * rank - 7)) / 2;

    private static int Material(char piece) => char.ToUpperInvariant(piece) switch
    {
        'P' => 1,
        'N' or 'B' => 3,
        'R' => 5,
        'Q' => 9,
        _ => 0
    };

    private static bool IsOpenFile(IReadOnlyList<char> pieces, int file)
    {
        for (int rank = 0; rank < 8; rank++)
            if (pieces[rank * 8 + file] is 'p' or 'P')
                return false;

        return true;
    }
}