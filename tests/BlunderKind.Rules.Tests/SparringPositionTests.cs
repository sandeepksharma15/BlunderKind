using BlunderKind.Application;
using BlunderKind.Domain;
using Xunit;

namespace BlunderKind.Rules.Tests;

public sealed class SparringPositionTests
{
    public static TheoryData<SparringPosition> Presets => new(SparringPosition.All);

    [Theory]
    [MemberData(nameof(Presets))]
    public void EndgamePresets_AreLegalAndInProgress(SparringPosition preset)
    {
        ChessPosition start = new AnalysisStudy(ChessGame.LoadPosition, preset.Fen).ReadSetup();
        LocalChessGame replay = new(ChessGame.LoadPosition(start.Fen));
        Assert.Equal(preset.Fen, start.Fen);
        Assert.Null(replay.Outcome);
        Assert.NotEmpty(replay.GetLegalMoves());
    }

    [Fact]
    public void ReadSetup_RejectsCheckAgainstTheSideWaitingToMove()
    {
        const string fen = "7k/8/8/8/8/8/7Q/4K3 w - - 0 1";
        Assert.Throws<FormatException>(() => new AnalysisStudy(ChessGame.LoadPosition, fen).ReadSetup());
    }
}
