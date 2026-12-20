using BlunderKind.Domain;

namespace BlunderKind.Application;

public delegate Task<ComputerMoveCandidates> AnalyzeChessPosition(ChessPosition position, int depth,
    int candidateCount, CancellationToken cancellationToken);

public sealed record ComputerMoveCandidate(string Move, int Centipawns, int? MateIn, IReadOnlyList<string>? Continuation = null);

public sealed record ComputerMoveCandidates(string BestMove, IReadOnlyList<ComputerMoveCandidate> Candidates);

public delegate Task<ComputerMoveCandidates> FindComputerCandidates(IReadOnlyList<string> moves,
    int depth, int candidateCount, CancellationToken cancellationToken);

public delegate Task<IReadOnlyList<ComputerMoveCandidates?>> AnalyzeGamePositions(string[] moves, int positionCount, int depth,
    IProgress<(int Done, int Total)> progress, CancellationToken cancellationToken);

public delegate Task<ComputerMoveCandidates> AnalyzeChessMoves(ChessPosition position, int depth,
    IReadOnlyList<string> moves, CancellationToken cancellationToken);
