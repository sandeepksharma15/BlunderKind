using BlunderKind.Application;
using BlunderKind.Domain;
using BlunderKind.Rules;
using Xunit;

namespace BlunderKind.Training.Tests;

public sealed class RefutationPracticeTests
{
    [Fact]
    public void TryPlay_AlternateReplyLeavesRecordedLine_WithoutChangingGameHistory()
    {
        string[] history = ["f2f3"];
        string[] line = ["e7e5", "b1c3", "g8f6"];
        LocalChessGame board = new(new ChessGame());
        Assert.True(board.TryPlay(new(history[0])));
        RefutationPractice practice = new(board, history, line);

        Assert.Equal(ChessColor.Black, practice.Opponent);
        Assert.Equal("e7e5", practice.RecordedMove);
        Assert.False(practice.TryPlay("a2a3"));
        Assert.True(practice.TryPlay("e7e5"));
        Assert.False(practice.IsOpponentTurn);
        Assert.Equal("b1c3", practice.RecordedMove);
        Assert.True(practice.TryPlay("e2e4"));

        Assert.Null(practice.RecordedMove);
        Assert.Equal(["f2f3", "e7e5", "e2e4"], practice.Moves);
        Assert.Equal(["f2f3"], history);
        Assert.Equal(["e7e5", "b1c3", "g8f6"], line);
    }

    [Fact]
    public void TryPlay_RecordedReplyMates_StopsTheSandbox()
    {
        string[] history = ["f2f3", "e7e5", "g2g4"];
        LocalChessGame board = new(new ChessGame());
        foreach (string move in history)
            Assert.True(board.TryPlay(new(move)));

        RefutationPractice practice = new(board, history, ["d8h4"]);
        Assert.True(practice.TryPlay("d8h4"));
        Assert.Equal(new ChessOutcome(ChessEndReason.Checkmate, ChessColor.Black), practice.Outcome);
        Assert.Empty(practice.LegalMoves);
        Assert.False(practice.TryPlay("b1c3"));
    }
}
