using BlunderKind.Application;
using BlunderKind.Domain;
using BlunderKind.Rules;
using Xunit;

namespace BlunderKind.Intelligence.Tests;

public sealed class PersonalityMoveSelectorTests
{
    [Theory]
    [InlineData("rafe-ember", "d2d4")]
    [InlineData("calder-slate", "e1g1")]
    public void Choose_CloseScores_UsesTheOpponentsStyle(string id, string expectedMove)
    {
        StockfishOpponent opponent = StockfishOpponent.Find(id)! with { Variation = 1 };
        char[] pieces = new char[64];
        Place(pieces, "e1", 'K');
        Place(pieces, "h1", 'R');
        Place(pieces, "d2", 'P');
        ComputerMoveCandidates search = new("d2d4", [new("d2d4", 24, null), new("e1g1", 20, null)]);
        ChessMove[] legalMoves = [new("d2d4"), new("e1g1")];

        string chosen = PersonalityMoveSelector.Choose(opponent, search, pieces, legalMoves, new Random(0));

        Assert.Equal(expectedMove, chosen);
    }

    [Theory]
    [InlineData("pippin-thimble", "f3e5")]
    [InlineData("lady-vesper", "d2d4")]
    public void Choose_RiskyCapture_RespectsTheOpponentsTolerance(string id, string expectedMove)
    {
        StockfishOpponent opponent = StockfishOpponent.Find(id)! with { Variation = 1 };
        char[] pieces = new char[64];
        Place(pieces, "d2", 'P');
        Place(pieces, "f3", 'N');
        Place(pieces, "e5", 'q');
        ChessMove[] legalMoves = [new("d2d4"), new("f3e5")];
        ComputerMoveCandidates search = new("d2d4", [new("d2d4", 55, null), new("f3e5", -95, null)]);

        string chosen = PersonalityMoveSelector.Choose(opponent, search, pieces, legalMoves, new Random(0));

        Assert.Equal(expectedMove, chosen);
    }

    [Fact]
    public void Choose_OptionalPracticePreferenceRewardsLegalChecksWithinTolerance()
    {
        const string fen = "6k1/8/8/8/8/5Q2/8/K7 w - - 0 1";
        IChessGame position = ChessGame.LoadPosition(fen);
        StockfishOpponent opponent = StockfishOpponent.Find("iona-flint")! with { Variation = 1, ScoreTolerance = 20 };
        ComputerMoveCandidates search = new("f3e3", [new("f3e3", 160, null), new("f3f7", 145, null)]);
        bool IsCheck(string uci)
        {
            IChessGame board = ChessGame.LoadPosition(fen);
            return board.TryPlay(new(uci)) && board.IsInCheck;
        }

        Assert.Equal("f3e3", PersonalityMoveSelector.Choose(opponent, search, position.Position.ReadPieces(), position.GetLegalMoves(), new Random(0)));
        Assert.Equal("f3f7", PersonalityMoveSelector.Choose(opponent, search, position.Position.ReadPieces(), position.GetLegalMoves(), new Random(0), IsCheck));
        ComputerMoveCandidates outsideTolerance = search with { Candidates = [search.Candidates[0], new("f3f7", 139, null)] };
        Assert.Equal("f3e3", PersonalityMoveSelector.Choose(opponent, outsideTolerance, position.Position.ReadPieces(),
            position.GetLegalMoves(), new Random(0), IsCheck));
    }

    [Fact]
    public void Choose_ForcedMate_PreservesTheEngineMove()
    {
        StockfishOpponent opponent = StockfishOpponent.Find("mira-moss")!;
        ComputerMoveCandidates search = new("h7h8q", [new("h7h8q", 0, 1), new("g6g7", 60, null)]);

        string chosen = PersonalityMoveSelector.Choose(opponent, search, new char[64], [new("h7h8q"), new("g6g7")], new Random(0));

        Assert.Equal("h7h8q", chosen);
    }

    private static void Place(char[] pieces, string square, char piece) => pieces[('8' - square[1]) * 8 + square[0] - 'a'] = piece;
}