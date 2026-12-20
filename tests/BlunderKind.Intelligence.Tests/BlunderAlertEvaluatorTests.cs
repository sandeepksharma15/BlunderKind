using BlunderKind.Application;
using BlunderKind.Intelligence;
using Xunit;

namespace BlunderKind.Intelligence.Tests;

public sealed class BlunderAlertEvaluatorTests
{
    [Theory]
    [InlineData(50, 150, null, null, BlunderAlertKind.LargeEvaluationDrop)]
    [InlineData(50, 149, null, null, null)]
    [InlineData(120, -180, null, null, null)]
    [InlineData(0, 0, null, 1, BlunderAlertKind.AllowsForcedMate)]
    [InlineData(0, 0, -2, 1, null)]
    [InlineData(0, 0, null, -1, null)]
    public async Task EvaluateAsync_ScoresBothPositions_FromTheMoversPerspective(
        int best, int reply, int? bestMate, int? replyMate, BlunderAlertKind? expected)
    {
        static ComputerMoveCandidates Score(string move, int score, int? mate)
            => new(move, [new(move, score, mate)]);

        Task<ComputerMoveCandidates> Analyze(IReadOnlyList<string> moves, int depth, int count, CancellationToken cancellationToken)
        {
            Assert.Equal(1, count);
            Assert.Equal(moves.Count == 0 ? 11 : 10, depth);
            return Task.FromResult(moves.Count == 0 ? Score("e2e4", best, bestMate) : Score("e7e5", reply, replyMate));
        }

        BlunderAlertKind? result = await BlunderAlertEvaluator.EvaluateAsync(Analyze, ["g2g4"], TestContext.Current.CancellationToken);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(200, null)]
    [InlineData(201, BlunderAlertKind.LargeEvaluationDrop)]
    public async Task EvaluateAsync_GuardRequiresMoreThanTwoPawns(int loss, BlunderAlertKind? expected)
    {
        Task<ComputerMoveCandidates> Analyze(IReadOnlyList<string> moves, int depth, int count, CancellationToken cancellationToken)
            => Task.FromResult(moves.Count == 0
                ? new ComputerMoveCandidates("e2e4", [new("e2e4", 50, null)])
                : new ComputerMoveCandidates("e7e5", [new("e7e5", loss - 50, null)]));

        BlunderAlertKind? result = await BlunderAlertEvaluator.EvaluateAsync(Analyze, ["g2g4"],
            TestContext.Current.CancellationToken, minimumLoss: 201);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task EvaluateAsync_EnginePreferredMove_SkipsTheReplySearch()
    {
        static Task<ComputerMoveCandidates> Analyze(IReadOnlyList<string> moves, int depth, int count, CancellationToken cancellationToken)
        {
            Assert.Empty(moves);
            return Task.FromResult(new ComputerMoveCandidates("e2e4", [new("e2e4", 20, null)]));
        }

        BlunderAlertKind? result = await BlunderAlertEvaluator.EvaluateAsync(Analyze, ["e2e4"], TestContext.Current.CancellationToken);

        Assert.Null(result);
    }
}
