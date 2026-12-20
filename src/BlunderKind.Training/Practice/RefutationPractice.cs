using BlunderKind.Application;
using BlunderKind.Domain;

namespace BlunderKind.Training;

public sealed class RefutationPractice
{
    private readonly LocalChessGame _board;
    private readonly List<string> _moves;
    private readonly string[] _line;
    private int _lineIndex;

    public RefutationPractice(LocalChessGame board, IReadOnlyList<string> playedMoves, IReadOnlyList<string> line)
    {
        ArgumentOutOfRangeException.ThrowIfZero(playedMoves.Count);
        _board = board;
        _moves = [.. playedMoves];
        _line = [.. line];
        Opponent = board.Position.SideToMove;
    }

    public ChessColor Opponent { get; }

    public ChessPosition Position => _board.Position;

    public ChessOutcome? Outcome => _board.Outcome;

    public string? LastMoveNotation => _board.LastMoveNotation;

    public string LastMove => _moves[^1];

    public bool IsOpponentTurn => Position.SideToMove == Opponent;

    public IReadOnlyList<string> Moves => _moves;

    public IReadOnlyList<ChessMove> LegalMoves => _board.GetLegalMoves();

    public string? RecordedMove => _lineIndex < _line.Length ? _line[_lineIndex] : null;

    public bool TryPlay(string uci)
    {
        if (!LegalMoves.Any(move => move.Uci == uci) || !_board.TryPlay(new(uci)))
            return false;

        _lineIndex = RecordedMove == uci ? _lineIndex + 1 : _line.Length;
        _moves.Add(uci);
        return true;
    }
}
