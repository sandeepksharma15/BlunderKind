using System.Security.Cryptography;
using System.Text;
using BlunderKind.Application;
using BlunderKind.Domain;

namespace BlunderKind.Training;

public sealed record RepertoireCard(string Key, RepertoireExercise Exercise);

public sealed record RepertoireReply(string StartingFen, ChessMove Move, string Notation);

public sealed record RepertoireExercise : LessonMove
{
    internal RepertoireExercise(ChessPosition position, string[] moves, string savedNotation,
        RepertoireReply? opponentReply, string[] notes)
        : base($"{position.SideToMove} to move. Play a move from your repertoire.",
            moves.Length == 1 ? $"Your saved move is {savedNotation}." : $"Your saved moves are {savedNotation}.",
            position.Fen, moves[0])
    {
        SideToMove = position.SideToMove;
        SavedNotation = savedNotation;
        Alternatives = moves[1..];
        OpponentReply = opponentReply;
        Notes = notes;
    }

    public ChessColor SideToMove { get; }

    public string SavedNotation { get; }

    public RepertoireReply? OpponentReply { get; }

    public IReadOnlyList<string> Notes { get; }
}

public static class RepertoireTraining
{
    private static readonly int[] _legacyIntervals = [1, 3, 7, 14, 30, 60, 120];

    public static IReadOnlyList<RepertoireCard> Build(IEnumerable<(AnalysisStudy Study, ChessColor Side)> studies)
    {
        Dictionary<string, CardPosition> cards = [with(StringComparer.Ordinal)];
        foreach ((AnalysisStudy study, ChessColor side) in studies)
        {
            Stack<AnalysisNode> pending = new();
            pending.Push(study.Root);
            while (pending.TryPop(out AnalysisNode? node))
            {
                foreach (AnalysisNode branch in node.Variations)
                    pending.Push(branch);

                if (node.Position.SideToMove != side || node.Variations.Count == 0)
                    continue;

                string positionKey = node.Position.RepetitionKey;
                if (!cards.TryGetValue(positionKey, out CardPosition? card))
                {
                    RepertoireReply? reply = node.Parent is { } parent && node.Move is ChessMove move
                        ? new(parent.Position.Fen, move, node.Notation ?? move.Uci) : null;
                    card = new(node.Position, reply);
                    cards.Add(positionKey, card);
                }

                foreach (AnalysisNode branch in node.Variations)
                {
                    if (branch.Move is { } move)
                    {
                        string notation = branch.Notation ?? move.Uci;
                        card.Moves.TryAdd(move.Uci, notation);
                        if (!string.IsNullOrWhiteSpace(branch.Note))
                            card.Notes.TryAdd(move.Uci, $"{notation} · {branch.Note}");
                    }
                }
            }
        }

        return [.. cards.Values.Select(CreateCard)];
    }

    public static RepertoireReview Schedule(string cardKey, RepertoireReview? previous, bool recalled, DateTimeOffset now)
    {
        SpacedReviewSchedule current = SpacedReviewSchedule.New(now);
        if (previous is not null)
        {
            int interval = previous.IntervalDays;
            if (interval == 0 && previous.Level > 0)
                interval = _legacyIntervals[Math.Min(previous.Level - 1, _legacyIntervals.Length - 1)];

            current = new(previous.EaseFactor, interval, previous.Level, previous.DueAt);
        }

        SpacedReviewSchedule scheduled = SpacedReviewScheduler.Schedule(current, recalled, now);
        return new(cardKey, scheduled.Repetitions, scheduled.DueAt)
        {
            IntervalDays = scheduled.IntervalDays,
            EaseFactor = scheduled.EaseFactor,
            Attempts = (previous?.Attempts ?? 0) + 1,
            CorrectAttempts = (previous?.CorrectAttempts ?? 0) + (recalled ? 1 : 0)
        };
    }

    private static RepertoireCard CreateCard(CardPosition card)
    {
        string[] moves = [.. card.Moves.Keys];
        string identity = card.Position.RepetitionKey + "|" + string.Join(' ', moves);
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        string notation = string.Join(", ", card.Moves.Values);
        RepertoireExercise exercise = new(card.Position, moves, notation, card.OpponentReply, [.. card.Notes.Values]);
        return new(key, exercise);
    }

    private sealed record CardPosition(ChessPosition Position, RepertoireReply? OpponentReply)
    {
        public SortedDictionary<string, string> Moves { get; } = [with(StringComparer.Ordinal)];
        public SortedDictionary<string, string> Notes { get; } = [with(StringComparer.Ordinal)];
    }
}
