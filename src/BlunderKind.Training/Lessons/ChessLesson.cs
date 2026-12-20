using BlunderKind.Domain;

namespace BlunderKind.Training;

public abstract record LessonExercise(string Prompt, string Explanation);

public record LessonChoice(string Prompt, string Explanation, IReadOnlyList<string> Options, int Answer, string? Fen = null)
    : LessonExercise(Prompt, Explanation);

public sealed record LessonVisualization(string Prompt, string Explanation, IReadOnlyList<string> Options, int Answer,
    string Fen, IReadOnlyList<string> Moves) : LessonChoice(Prompt, Explanation, Options, Answer, Fen);

public sealed record LessonSquare(string Prompt, string Explanation, string Fen, string Square)
    : LessonExercise(Prompt, Explanation);

public enum LessonMoveGoal
{
    Exact,
    Check,
    Mate,
    SafeDestination,
    MateWithAnyPiece
}

public record LessonMove(string Prompt, string Explanation, string Fen, string Solution, LessonMoveGoal Goal = LessonMoveGoal.Exact)
    : LessonExercise(Prompt, Explanation)
{
    public IReadOnlyList<string> Alternatives { get; init; } = [];
}

public sealed record LessonPuzzle(string Prompt, string Explanation, string Fen, IReadOnlyList<string> Line, bool EndsInMate)
    : LessonMove(Prompt, Explanation, Fen, Line[0])
{
    public LichessPuzzleSource? Source { get; init; }
}

public sealed record LichessPuzzleSource(string Id, string Rating, string Notation, ChessColor SideToMove);

public sealed record ChessLesson(string Title, string Instruction, IReadOnlyList<LessonExercise> Exercises)
{
    public override string ToString() => Title;
}

public sealed class ChessLessonSession
{
    private readonly Func<string, IChessGame> _loadPosition;
    private IChessGame? _board;
    private ChessMove[] _legalMoves = [];
    private IChessGame? _visualizationEnd;
    private int _puzzleMoveIndex;

    public ChessLessonSession(ChessLesson lesson, Func<string, IChessGame> loadPosition, int startAt = 0)
    {
        ArgumentOutOfRangeException.ThrowIfZero(lesson.Exercises.Count);
        Lesson = lesson;
        _loadPosition = loadPosition;
        Index = Math.Clamp(startAt, 0, lesson.Exercises.Count - 1);
        LoadExercise();
    }

    public ChessLesson Lesson { get; }

    public int Index { get; private set; }

    public LessonExercise Exercise => Lesson.Exercises[Index];

    public ChessPosition? Position => _board?.Position;

    public IReadOnlyList<ChessMove> LegalMoves => _legalMoves;

    public bool Answered { get; private set; }

    public bool IsRepertoireReplyPending { get; private set; }

    public bool IsLastExercise => Index == Lesson.Exercises.Count - 1;

    public bool StudyingDiagram => Exercise is LessonVisualization && _visualizationEnd is null;

    public bool PiecesHidden => _visualizationEnd is not null && !Answered;

    public IReadOnlyList<string> VisualizationMoves { get; private set; } = [];

    public bool ChooseOption(int index)
        => !Answered && !StudyingDiagram && Exercise is LessonChoice choice && Answer(index == choice.Answer);

    public bool ChooseSquare(string square)
        => !Answered && Exercise is LessonSquare question && Answer(square == question.Square);

    public bool BeginRepertoireReply()
    {
        if (Exercise is not RepertoireExercise { OpponentReply: { } reply } || IsRepertoireReplyPending || Answered)
            return false;

        _board = _loadPosition(reply.StartingFen);
        _legalMoves = [];
        IsRepertoireReplyPending = true;
        return true;
    }

    public void PlayRepertoireReply()
    {
        if (!IsRepertoireReplyPending || Exercise is not RepertoireExercise { OpponentReply: { } reply } exercise)
            return;

        if (_board is null || !_board.TryPlay(reply.Move) || _board.Position.Fen != exercise.Fen)
            _board = _loadPosition(exercise.Fen);

        _legalMoves = [.. _board.GetLegalMoves()];
        IsRepertoireReplyPending = false;
    }

    public bool TryMove(ChessMove move)
    {
        if (Answered || Exercise is not LessonMove question || _board is null || !_legalMoves.Contains(move))
            return false;

        IChessGame trial = _loadPosition(_board.Position.Fen);
        if (!trial.TryPlay(move))
            return false;
        if (question is LessonPuzzle puzzle)
            return TryPuzzleMove(puzzle, trial, move);

        bool samePiece = move.Uci.AsSpan(0, 2).SequenceEqual(question.Solution.AsSpan(0, 2));
        bool solved = question.Goal switch
        {
            LessonMoveGoal.Check => samePiece && trial.IsInCheck,
            LessonMoveGoal.Mate => samePiece && trial.BoardOutcome?.Reason == ChessEndReason.Checkmate,
            LessonMoveGoal.MateWithAnyPiece => trial.BoardOutcome?.Reason == ChessEndReason.Checkmate,
            LessonMoveGoal.SafeDestination => samePiece && !trial.GetLegalMoves().Any(
                reply => reply.Uci.AsSpan(2, 2).SequenceEqual(move.Uci.AsSpan(2, 2))),
            _ => move.Uci == question.Solution || question.Alternatives.Contains(move.Uci)
        };
        if (!solved)
            return false;

        _board = trial;
        return Answer(true);
    }

    private bool TryPuzzleMove(LessonPuzzle puzzle, IChessGame trial, ChessMove move)
    {
        bool mates = puzzle.EndsInMate && trial.BoardOutcome?.Reason == ChessEndReason.Checkmate;
        if (!mates && move.Uci != puzzle.Line[_puzzleMoveIndex])
            return false;

        if (mates || _puzzleMoveIndex + 1 == puzzle.Line.Count)
        {
            if (puzzle.EndsInMate && !mates)
                throw new InvalidDataException("The recorded puzzle line did not end in mate.");

            _board = trial;
            return Answer(true);
        }

        ChessMove reply = new(puzzle.Line[_puzzleMoveIndex + 1]);
        if (!trial.TryPlay(reply))
            throw new InvalidDataException("The recorded puzzle reply is illegal.");

        _puzzleMoveIndex += 2;
        _board = trial;
        _legalMoves = [.. trial.GetLegalMoves()];
        return true;
    }

    public void HideDiagram() => HideDiagram(static (side, notation) => $"{side}: {notation}");

    public void HideDiagram(Func<ChessColor, string, string> formatMove)
    {
        if (Exercise is not LessonVisualization exercise || !StudyingDiagram || _board is not { } board)
            return;

        IChessGame final = _loadPosition(board.Position.Fen);
        List<string> notation = [];
        foreach (string coordinates in exercise.Moves)
        {
            ChessColor side = final.Position.SideToMove;
            if (!final.TryPlay(new ChessMove(coordinates)))
                throw new InvalidOperationException("A visualization move could not be played.");

            notation.Add(formatMove(side, final.LastMoveNotation ?? coordinates));
        }

        _visualizationEnd = final;
        VisualizationMoves = notation;
    }

    public void StudyDiagramAgain()
    {
        if (!PiecesHidden)
            return;

        _visualizationEnd = null;
        VisualizationMoves = [];
    }

    public void Reveal()
    {
        if (Answered || StudyingDiagram || IsRepertoireReplyPending)
            return;

        if (Exercise is LessonPuzzle puzzle)
        {
            while (!Answered)
            {
                if (!TryMove(new ChessMove(puzzle.Line[_puzzleMoveIndex])))
                    throw new InvalidDataException("The recorded puzzle solution is illegal.");
            }

            return;
        }

        if (Exercise is LessonMove move)
            TryMove(new ChessMove(move.Solution));

        Answer(true);
    }

    public bool Advance()
    {
        if (!Answered || IsLastExercise)
            return false;

        Index++;
        LoadExercise();
        return true;
    }

    private bool Answer(bool correct)
    {
        Answered = correct;
        if (correct && _visualizationEnd is { } final)
            _board = final;

        return correct;
    }

    private void LoadExercise()
    {
        _board = Exercise switch
        {
            LessonChoice { Fen: { } fen } => _loadPosition(fen),
            LessonSquare square => _loadPosition(square.Fen),
            LessonMove move => _loadPosition(move.Fen),
            _ => null
        };
        _legalMoves = Exercise is LessonMove && _board is { } board ? [.. board.GetLegalMoves()] : [];
        _visualizationEnd = null;
        _puzzleMoveIndex = 0;
        IsRepertoireReplyPending = false;
        VisualizationMoves = [];
        Answered = false;
    }
}
