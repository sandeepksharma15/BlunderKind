namespace BlunderKind.Application;

public sealed record RepertoireStudy(AnalysisStudyEntry Entry, string Pgn);

public sealed record RepertoireReview(string CardKey, int Level, DateTimeOffset DueAt)
{
    public int IntervalDays { get; init; }

    public double EaseFactor { get; init; } = 2.5;

    public int Attempts { get; init; }

    public int CorrectAttempts { get; init; }
}
