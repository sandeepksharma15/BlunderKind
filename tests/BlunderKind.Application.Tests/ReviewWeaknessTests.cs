using BlunderKind.Domain;
using Xunit;

namespace BlunderKind.Application.Tests;

public sealed class ReviewWeaknessTests
{
    [Theory]
    [InlineData("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 12", ReviewGamePhase.Opening)]
    [InlineData("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 13", ReviewGamePhase.Middlegame)]
    [InlineData("rn1qkb2/pppppppp/8/8/8/8/PPPPPPPP/RN1QKB2 w - - 0 13", ReviewGamePhase.Endgame)]
    [InlineData("rn1qkb2/pppppppp/8/8/8/8/PPPPPPPP/RN1QKB2 w - - 0 12", ReviewGamePhase.Endgame)]
    [InlineData("rnbqkb2/pppppppp/8/8/8/8/PPPPPPPP/RN1QKB2 w - - 0 13", ReviewGamePhase.Middlegame)]
    public void PhaseOf_UsesMoveNumberAndGivesLowMaterialPriority(string fen, ReviewGamePhase expected)
        => Assert.Equal(expected, ReviewWeaknesses.PhaseOf(new(fen, ChessColor.White, 0, string.Empty)));
}
