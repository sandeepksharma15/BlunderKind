using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using BlunderKind.Domain;

namespace BlunderKind.Application;

public sealed class AnalysisNode
{
    private readonly List<AnalysisNode> _variations = [];
    private readonly List<byte> _glyphs = [];
    private readonly List<AnalysisBoardMark> _boardMarks = [];

    internal AnalysisNode(ChessPosition position, AnalysisNode? parent = null, ChessMove? move = null, string? notation = null)
        => (Position, Parent, Move, Notation) = (position, parent, move, notation);

    public ChessPosition Position { get; }
    public AnalysisNode? Parent { get; }
    public ChessMove? Move { get; }
    public string? Notation { get; }
    public string? Note { get; private set; }
    public IReadOnlyList<byte> AnnotationGlyphs => _glyphs;
    public IReadOnlyList<AnalysisBoardMark> BoardMarks => _boardMarks;
    public byte MoveMark => _glyphs.Find(glyph => glyph is >= 1 and <= 6);
    public IReadOnlyList<AnalysisNode> Variations => _variations;
    public AnalysisNode? Next => Preferred ?? (_variations.Count > 0 ? _variations[0] : null);
    internal AnalysisNode? Preferred { get; set; }
    internal int MoveNumber => int.Parse(Position.Fen[(Position.Fen.LastIndexOf(' ') + 1)..], CultureInfo.InvariantCulture);

    internal void SetAnnotation(string? note, byte mark)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(mark, (byte)6);
        Note = string.IsNullOrWhiteSpace(note) ? null : note.ReplaceLineEndings("\n").Trim();
        if (mark == MoveMark)
            return;

        _glyphs.RemoveAll(glyph => glyph is >= 1 and <= 6);
        if (mark != 0)
            _glyphs.Insert(0, mark);
    }

    internal void SetBoardMarks(IReadOnlyList<AnalysisBoardMark> marks)
    {
        AnalysisBoardMark[] distinct = [.. marks.Distinct()];
        _boardMarks.Clear();
        _boardMarks.AddRange(distinct);
    }

    internal void AddBoardMark(AnalysisBoardMark mark)
    {
        if (!_boardMarks.Contains(mark))
            _boardMarks.Add(mark);
    }

    internal void AddComment(string note) => Note = Note is null ? note : $"{Note}\n{note}";

    internal void AddGlyph(byte glyph)
    {
        if (!_glyphs.Contains(glyph))
            _glyphs.Add(glyph);
    }

    internal AnalysisNode Add(ChessMove move, IChessGame board)
        => Add(move, board.Position, board.LastMoveNotation ?? move.Uci);

    internal AnalysisNode Add(ChessMove move, ChessPosition position, string notation)
    {
        AnalysisNode? existing = _variations.FirstOrDefault(node => node.Move == move);
        if (existing is not null)
            return existing;

        AnalysisNode variation = new(position, this, move, notation);
        _variations.Add(variation);
        return variation;
    }
}

public sealed partial class AnalysisStudy
{
    public const int MaximumPgnLength = 512_000;
    public const int MaximumPgnCollectionLength = 4_096_000;
    public const int MaximumPgnGames = 200;
    public const string InitialFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";
    private const int _maximumVariationDepth = 64;
    private static readonly string[] _standardTags = ["Event", "Site", "Date", "Round", "White", "Black", "Result"];
    private readonly Dictionary<string, string> _tags = [with(StringComparer.Ordinal)];
    private readonly Func<string, IChessGame> _load;
    private IChessGame _board;

    public AnalysisStudy(Func<string, IChessGame> load, string fen = InitialFen)
    {
        _load = load;
        _board = LoadPosition(fen);
        Root = Current = new(_board.Position);
    }

    public AnalysisNode Root { get; }
    public AnalysisNode Current { get; private set; }
    public IReadOnlyList<ChessMove> LegalMoves => _board.GetLegalMoves();
    public bool IsInCheck => _board.IsInCheck;

    public bool HasOpeningLineFor(ChessColor side) => Root.Position.Fen == InitialFen && side switch
    {
        ChessColor.White => Root.Variations.Count > 0,
        ChessColor.Black => Root.Variations.Any(first => first.Variations.Count > 0),
        _ => false
    };

    /// <summary>Validates the current position as a standalone setup.</summary>
    public ChessPosition ReadSetup()
    {
        ChessPosition position = Current.Position;
        string[] fields = position.Fen.Split(' ');
        fields[1] = position.SideToMove == ChessColor.White ? "b" : "w";
        fields[3] = "-";
        if (_load(string.Join(' ', fields)).IsInCheck)
            throw new FormatException("The side waiting to move cannot already be in check.");

        return position;
    }

    public void SetCurrentMoveBoardMarks(IReadOnlyList<AnalysisBoardMark> marks)
    {
        if (Current.Move is null)
            throw new InvalidOperationException("Choose a move to annotate.");

        Current.SetBoardMarks(marks);
    }

    public void AnnotateCurrentMove(string? note, byte mark)
    {
        if (Current.Move is null)
            throw new InvalidOperationException("Choose a move to annotate.");

        Current.SetAnnotation(note, mark);
    }

    public IReadOnlyList<AnalysisNode> PreviewLine(IReadOnlyList<string> moves)
    {
        IChessGame preview = _load(Current.Position.Fen);
        AnalysisNode node = Current;
        List<AnalysisNode> positions = [];
        foreach (string uci in moves)
        {
            ChessMove move = new(uci);
            if (!preview.TryPlay(move))
                break;

            node = new(preview.Position, node, move, preview.LastMoveNotation ?? move.Uci);
            positions.Add(node);
        }

        return positions;
    }

    public bool AddPreviewLine(IReadOnlyList<AnalysisNode> preview)
    {
        AnalysisNode source = Current;
        foreach (AnalysisNode position in preview)
        {
            if (position.Parent != source || position.Move is null)
                return false;

            source = position;
        }

        AnalysisNode parent = Current;
        foreach (AnalysisNode position in preview)
        {
            ChessMove move = position.Move!.Value;
            AnalysisNode child = parent.Add(move, position.Position, position.Notation ?? move.Uci);
            parent.Preferred = child;
            parent = child;
        }

        return preview.Count > 0;
    }

    public bool TryPlay(ChessMove move)
    {
        if (!_board.TryPlay(move))
            return false;

        AnalysisNode parent = Current;
        Current = parent.Add(move, _board);
        parent.Preferred = Current;
        return true;
    }

    public void GoTo(AnalysisNode node)
    {
        if (node != Root && node != Current.Parent && node.Parent != Current)
            throw new ArgumentException("Choose the start or an adjacent position in the study.", nameof(node));

        if (node.Parent is { } parent && parent == Current)
            parent.Preferred = node;

        _board = _load(node.Position.Fen);
        Current = node;
    }

    public static AnalysisStudy FromCompletedGame(Func<string, IChessGame> load, ChessGameSave game,
        IReadOnlyDictionary<int, string> notes)
    {
        ChessOutcome outcome = game.Outcome ?? throw new InvalidOperationException("Choose a completed game.");
        AnalysisStudy study = new(load, game.Settings.StartingFen ?? InitialFen);
        study._tags["Date"] = game.UpdatedAt.ToString("yyyy.MM.dd", CultureInfo.InvariantCulture);
        if (game.Settings.ResolveOpponent()?.Name is { } opponent)
        {
            string tag = game.Settings.PlayerColor == ChessColor.White ? "Black" : "White";
            study._tags[tag] = opponent.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        study._tags["Result"] = outcome.Winner switch
        {
            ChessColor.White => "1-0",
            ChessColor.Black => "0-1",
            _ => "1/2-1/2"
        };
        if (game.Settings.Chess960Index.HasValue)
            study._tags["Variant"] = "Chess960";

        for (int index = 0; index < game.Moves.Length; index++)
        {
            if (!study.TryPlay(new(game.Moves[index])))
                throw new InvalidDataException("The saved game contains an illegal move.");

            if (notes.TryGetValue(index + 1, out string? note))
                study.AnnotateCurrentMove(note, 0);
        }

        return study;
    }

    public static AnalysisStudy FromPgn(Func<string, IChessGame> load, string pgn)
    {
        if (string.IsNullOrWhiteSpace(pgn) || pgn.Length > MaximumPgnLength)
            throw new FormatException("Choose one PGN game up to 512,000 characters.");

        int offset = pgn[0] == '\uFEFF' ? 1 : 0;
        return ReadPgnGame(load, pgn, ref offset, collection: false, CancellationToken.None);
    }

    public static IReadOnlyList<AnalysisStudy> FromPgnCollection(Func<string, IChessGame> load, string pgn,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pgn) || pgn.Length > MaximumPgnCollectionLength)
            throw new FormatException("Choose a PGN file up to 4,096,000 characters.");

        int offset = pgn[0] == '\uFEFF' ? 1 : 0;
        List<AnalysisStudy> games = [];
        while ((offset = SkipTrivia(pgn, offset)) < pgn.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (games.Count == MaximumPgnGames)
                throw new FormatException("Choose a PGN file with at most 200 games.");

            int start = offset;
            games.Add(ReadPgnGame(load, pgn, ref offset, collection: true, cancellationToken));
            if (offset - start > MaximumPgnLength)
                throw new FormatException("Each PGN game must fit within 512,000 characters.");
        }

        if (games.Count == 0)
            throw new FormatException("Choose a PGN file with at least one game.");

        return games;
    }

    public static IReadOnlyDictionary<string, string> ReadPgnTags(string pgn)
    {
        int offset = pgn.Length > 0 && pgn[0] == '\uFEFF' ? 1 : 0;
        return ReadHeaders(pgn, ref offset, []).ToDictionary(tag => tag.Key,
            tag => Regex.Replace(tag.Value, """\\(["\\])""", "$1"), StringComparer.Ordinal);
    }

    private static Dictionary<string, string> ReadHeaders(string pgn, ref int offset, List<string> openingComments)
    {
        Dictionary<string, string> tags = [with(StringComparer.Ordinal)];
        while (true)
        {
            offset = SkipTrivia(pgn, offset);
            Match header = PgnTag().Match(pgn, offset);
            if (header.Success)
            {
                tags[header.Groups["name"].Value] = header.Groups["value"].Value;
                offset += header.Length;
                continue;
            }

            Match comment = PgnToken().Match(pgn, offset);
            if (!comment.Groups["comment"].Success)
                break;

            openingComments.Add(ReadComment(comment.Value));
            offset += comment.Length;
        }

        return tags;
    }

    private static AnalysisStudy ReadPgnGame(Func<string, IChessGame> load, string pgn, ref int offset, bool collection,
        CancellationToken cancellationToken)
    {
        List<string> openingComments = [];
        Dictionary<string, string> tags = ReadHeaders(pgn, ref offset, openingComments);
        if (tags.GetValueOrDefault("SetUp") == "1" && !tags.ContainsKey("FEN"))
            throw new FormatException("The PGN setup tag requires a FEN position.");

        if (tags.TryGetValue("Variant", out string? variant)
            && !variant.Equals("Standard", StringComparison.OrdinalIgnoreCase)
            && !variant.Equals("Chess", StringComparison.OrdinalIgnoreCase)
            && !variant.Equals("Chess960", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("Choose a standard chess or Chess960 PGN.");
        }

        string? fen = tags.GetValueOrDefault("FEN");
        if (string.Equals(variant, "Chess960", StringComparison.OrdinalIgnoreCase)
            && (fen is null || fen.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [_, _, var rights, ..]
                && rights.IndexOfAny(['K', 'Q', 'k', 'q']) >= 0))
        {
            throw new FormatException("Chess960 PGN requires a FEN with rook-file castling rights, or a dash if castling is unavailable.");
        }

        AnalysisStudy study = new(load, fen ?? InitialFen);
        foreach ((string name, string value) in tags)
            study._tags[name] = value;

        AnalysisNode current = study.Root;
        foreach (string comment in openingComments)
            ReadBoardComment(current, comment);

        IChessGame board = study._board;
        Stack<AnalysisNode> resume = new();
        List<string> leadingComments = [];
        bool startingVariation = false;
        while ((offset = SkipTrivia(pgn, offset)) < pgn.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Match token = PgnToken().Match(pgn, offset);
            if (!token.Success)
                throw new FormatException("The PGN contains an invalid token.");

            offset += token.Length;
            string value = token.Value;
            if (token.Groups["comment"].Success)
            {
                string comment = ReadComment(value);
                if (startingVariation)
                    leadingComments.Add(comment);
                else
                    ReadBoardComment(current, comment);
            }
            else if (token.Groups["annotation"].Success)
            {
                if (!startingVariation && current.Move.HasValue && ReadGlyph(value) is { } glyph)
                    current.AddGlyph(glyph);
            }
            else if (value == "(")
            {
                if (startingVariation || current.Parent is null || resume.Count >= _maximumVariationDepth)
                    throw new FormatException("The PGN contains an invalid variation.");

                resume.Push(current);
                startingVariation = true;
                current = current.Parent;
                board = load(current.Position.Fen);
            }
            else if (value == ")")
            {
                if (!resume.TryPop(out AnalysisNode? previous) || startingVariation)
                    throw new FormatException("The PGN contains an invalid closing parenthesis.");

                current = previous;
                board = load(current.Position.Fen);
            }
            else if (value is "1-0" or "0-1" or "1/2-1/2" or "*")
            {
                if (resume.Count == 0)
                {
                    study._tags["Result"] = value;
                    ReadTrailingComments(pgn, ref offset, current, collection);

                    break;
                }
            }
            else if (!token.Groups["number"].Success)
            {
                string notation = value.Replace('0', 'O');
                if (board.TryPlaySan(notation) is not { } move)
                    throw new IllegalPgnMoveException(value, current.MoveNumber);

                current = current.Add(move, board);
                if (startingVariation)
                {
                    foreach (string comment in leadingComments)
                        ReadBoardComment(current, comment);

                    leadingComments.Clear();
                    startingVariation = false;
                }
            }
        }

        if (resume.Count != 0)
            throw new FormatException("The PGN contains an unclosed variation.");

        study.GoTo(study.Root);
        return study;
    }

    public string ToPgn()
    {
        string? recorded = _tags.GetValueOrDefault("Result");
        string result = recorded is "1-0" or "0-1" or "1/2-1/2" ? recorded : "*";
        StringBuilder text = new();
        foreach (string tag in _standardTags)
        {
            string fallback = tag == "Date" ? "????.??.??" : "?";
            text.Append('[').Append(tag).Append(" \"").Append(tag == "Result" ? result : _tags.GetValueOrDefault(tag, fallback)).AppendLine("\"]");
        }

        foreach ((string name, string value) in _tags)
        {
            if (name is not ("FEN" or "SetUp") && !_standardTags.Contains(name))
                text.Append('[').Append(name).Append(" \"").Append(value).AppendLine("\"]");
        }

        if (ChessPosition.HasChess960CastlingRights(Root.Position.Fen) && !_tags.ContainsKey("Variant"))
            text.AppendLine("[Variant \"Chess960\"]");

        if (Root.Position.Fen != InitialFen)
        {
            text.AppendLine("[SetUp \"1\"]");
            text.Append("[FEN \"").Append(Root.Position.Fen).AppendLine("\"]");
        }

        text.AppendLine();
        if (Root.Note is { } openingNote)
        {
            WriteComment(text, openingNote);
            text.Append(' ');
        }
        if (Root.BoardMarks.Count > 0)
        {
            WriteBoardMarks(text, Root.BoardMarks);
            text.Append(' ');
        }

        if ((Root.Variations.Count > 0 ? Root.Variations[0] : null) is { } first)
        {
            WritePgnLine(text, first, includeSiblings: true, depth: 0);
            text.Append(' ');
        }

        text.AppendLine(result);
        return text.ToString();
    }

    private IChessGame LoadPosition(string fen)
    {
        string[] fields = fen.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != 6 || fields[1] is not ("w" or "b") || !CastlingRights().IsMatch(fields[2])
            || !EnPassantSquare().IsMatch(fields[3])
            || !int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out _)
            || !int.TryParse(fields[5], NumberStyles.None, CultureInfo.InvariantCulture, out int number) || number < 1)
        {
            throw new FormatException("Enter a FEN with six valid fields.");
        }

        string[] ranks = fields[0].Split('/');
        if (ranks.Length != 8 || ranks.Any(rank => rank.Any(symbol => !"12345678prnbqkPRNBQK".Contains(symbol))
            || rank.Sum(symbol => char.IsDigit(symbol) ? symbol - '0' : 1) != 8))
        {
            throw new FormatException("Each FEN rank must describe eight squares.");
        }

        if (fields[0].Count(symbol => symbol == 'K') != 1 || fields[0].Count(symbol => symbol == 'k') != 1
            || ranks[0].IndexOfAny(['P', 'p']) >= 0 || ranks[7].IndexOfAny(['P', 'p']) >= 0)
        {
            throw new FormatException("Use one king per side and place pawns on ranks two through seven.");
        }

        IChessGame board = _load(string.Join(' ', fields));
        char[] pieces = board.Position.ReadPieces();
        int white = Array.IndexOf(pieces, 'K');
        int black = Array.IndexOf(pieces, 'k');
        if (Math.Abs(white / 8 - black / 8) <= 1 && Math.Abs(white % 8 - black % 8) <= 1)
            throw new FormatException("The kings must occupy nonadjacent squares.");

        return board;
    }

    private static int SkipTrivia(string pgn, int offset)
    {
        Match match = PgnTrivia().Match(pgn, offset);
        return match.Success ? offset + match.Length : offset;
    }

    private static void ReadTrailingComments(string pgn, ref int offset, AnalysisNode current, bool collection)
    {
        while ((offset = SkipTrivia(pgn, offset)) < pgn.Length)
        {
            Match token = PgnToken().Match(pgn, offset);
            if (!token.Groups["comment"].Success)
            {
                if (collection)
                    return;

                throw new FormatException("Import one PGN game at a time.");
            }

            ReadBoardComment(current, ReadComment(token.Value));
            offset += token.Length;
        }
    }

    private static string ReadComment(string token) => token[0] == '{'
        ? token[1..^1].ReplaceLineEndings("\n").Trim()
        : token[1..];

    private static byte? ReadGlyph(string token) => token switch
    {
        "!" => 1,
        "?" => 2,
        "!!" => 3,
        "??" => 4,
        "!?" => 5,
        "?!" => 6,
        _ => token[0] == '$' && byte.TryParse(token.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out byte glyph)
            ? glyph : null
    };

    private static void WriteComment(StringBuilder text, string note)
    {
        if (!note.Contains('}'))
        {
            text.Append('{').Append(note).Append('}');
            return;
        }

        // Brace comments end at the first closing brace. Line comments can carry it verbatim.
        foreach (string line in note.Split('\n'))
            text.Append(';').AppendLine(line);
    }

    private static void WritePgnLine(StringBuilder text, AnalysisNode first, bool includeSiblings, int depth)
    {
        if (depth > _maximumVariationDepth)
            throw new InvalidOperationException("The study has too many nested variations to export.");

        AnalysisNode? node = first;
        bool showBlackNumber = true;
        while (node is not null)
        {
            AnalysisNode parent = node.Parent!;
            if (parent.Position.SideToMove == ChessColor.White)
                text.Append(parent.MoveNumber).Append(". ");
            else if (showBlackNumber)
                text.Append(parent.MoveNumber).Append("... ");

            text.Append(node.Notation);
            foreach (byte glyph in node.AnnotationGlyphs)
                text.Append(" $").Append(glyph.ToString(CultureInfo.InvariantCulture));

            if (node.Note is { } note)
            {
                text.Append(' ');
                WriteComment(text, note);
            }

            if (node.BoardMarks.Count > 0)
            {
                text.Append(' ');
                WriteBoardMarks(text, node.BoardMarks);
            }

            showBlackNumber = node.Note is not null || node.AnnotationGlyphs.Count > 0 || node.BoardMarks.Count > 0;
            if (includeSiblings)
            {
                foreach (AnalysisNode sibling in parent.Variations.Where(variation => variation != node))
                {
                    text.Append(" (");
                    WritePgnLine(text, sibling, includeSiblings: false, depth + 1);
                    text.Append(')');
                    showBlackNumber = true;
                }
            }

            node = node.Variations.Count > 0 ? node.Variations[0] : null;
            if (node is not null)
                text.Append(' ');
            includeSiblings = true;
        }
    }

    [GeneratedRegex("""\G\[\s*(?<name>[A-Za-z0-9_]+)\s+"(?<value>[^"\\\r\n]*(?:\\["\\][^"\\\r\n]*)*)"\s*\]""")]
    private static partial Regex PgnTag();

    [GeneratedRegex("""\G(?:\s+|(?:\A|(?<=[\r\n]))%[^\r\n]*)+""")]
    private static partial Regex PgnTrivia();

    [GeneratedRegex("""\G(?:[()*]|1/2-1/2|1-0|0-1|(?<comment>\{[^}]*\}|;[^\r\n]*)|(?<number>\d+\.+|\.+)|(?<annotation>\$\d+|[!?]+)|[^\s()[\]{};$%*!?]+)""")]
    private static partial Regex PgnToken();

    [GeneratedRegex(@"^(?:-|K?Q?k?q?|[A-H]{0,2}[a-h]{0,2})$")]
    private static partial Regex CastlingRights();

    [GeneratedRegex(@"^(?:-|[a-h][36])$")]
    private static partial Regex EnPassantSquare();
}
