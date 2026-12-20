namespace BlunderKind.Application;

public readonly record struct BoardVision(ulong White, ulong Black, ulong Hanging)
{
    private static readonly (int Rank, int File)[] _orthogonal = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    private static readonly (int Rank, int File)[] _diagonal = [(-1, -1), (-1, 1), (1, -1), (1, 1)];
    private static readonly (int Rank, int File)[] _knight =
        [(-2, -1), (-2, 1), (-1, -2), (-1, 2), (1, -2), (1, 2), (2, -1), (2, 1)];

    public static BoardVision FromPieces(ReadOnlySpan<char> pieces)
    {
        ulong white = 0, black = 0, whitePieces = 0, blackPieces = 0;
        for (int square = 0; square < 64; square++)
        {
            char piece = pieces[square];
            if (piece == '\0')
                continue;

            bool isWhite = char.IsUpper(piece);
            int rank = square / 8;
            int file = square % 8;
            ulong attacks = char.ToLowerInvariant(piece) switch
            {
                'p' => PawnAttacks(rank, file, isWhite),
                'n' => Attacks(pieces, rank, file, _knight, sliding: false),
                'b' => Attacks(pieces, rank, file, _diagonal, sliding: true),
                'r' => Attacks(pieces, rank, file, _orthogonal, sliding: true),
                'q' => Attacks(pieces, rank, file, _orthogonal, sliding: true) | Attacks(pieces, rank, file, _diagonal, sliding: true),
                'k' => Attacks(pieces, rank, file, _orthogonal, sliding: false) | Attacks(pieces, rank, file, _diagonal, sliding: false),
                _ => 0
            };
            if (isWhite)
            {
                white |= attacks;
                if (piece != 'K')
                    whitePieces |= 1UL << square;
            }
            else
            {
                black |= attacks;
                if (piece != 'k')
                    blackPieces |= 1UL << square;
            }
        }

        return new(white, black, (whitePieces & black & ~white) | (blackPieces & white & ~black));
    }

    private static ulong PawnAttacks(int rank, int file, bool isWhite)
    {
        rank += isWhite ? -1 : 1;
        if ((uint)rank >= 8)
            return 0;

        ulong left = file > 0 ? 1UL << (rank * 8 + file - 1) : 0;
        ulong right = file < 7 ? 1UL << (rank * 8 + file + 1) : 0;
        return left | right;
    }

    private static ulong Attacks(ReadOnlySpan<char> pieces, int rank, int file,
        ReadOnlySpan<(int Rank, int File)> directions, bool sliding)
    {
        ulong attacks = 0;
        foreach ((int rankStep, int fileStep) in directions)
        {
            int y = rank + rankStep;
            int x = file + fileStep;
            while ((uint)y < 8 && (uint)x < 8)
            {
                int target = y * 8 + x;
                attacks |= 1UL << target;
                if (!sliding || pieces[target] != '\0')
                    break;

                y += rankStep;
                x += fileStep;
            }
        }

        return attacks;
    }
}
