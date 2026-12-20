using BlunderKind.Domain;
using Xunit;

namespace BlunderKind.Application.Tests;

public sealed class BoardVisionTests
{
    [Fact]
    public void FromPieces_SlidingAttackStopsAtBlockerAndFlagsAnUndefendedPiece()
    {
        ChessPosition position = new("4k3/8/8/8/n7/8/8/R3K3 w - - 0 1", ChessColor.White, 0, "");
        BoardVision vision = BoardVision.FromPieces(position.ReadPieces());

        Assert.True((vision.White & Square('a', '4')) != 0);
        Assert.True((vision.White & Square('a', '5')) == 0);
        Assert.True((vision.Black & Square('b', '2')) != 0);
        Assert.True((vision.Hanging & Square('a', '4')) != 0);
    }

    [Fact]
    public void FromPieces_PawnsDefendFriendlyPiecesWithoutAttackingForwardOrWrapping()
    {
        ChessPosition position = new("4k3/8/8/8/1B5r/P7/8/4K3 w - - 0 1", ChessColor.White, 0, "");
        BoardVision vision = BoardVision.FromPieces(position.ReadPieces());

        Assert.True((vision.White & Square('b', '4')) != 0);
        Assert.True((vision.Black & Square('b', '4')) != 0);
        Assert.True((vision.Hanging & Square('b', '4')) == 0);
        Assert.True((vision.White & Square('a', '4')) == 0);
        Assert.True((vision.White & Square('h', '5')) == 0);
    }

    private static ulong Square(char file, char rank) => 1UL << (('8' - rank) * 8 + file - 'a');
}
