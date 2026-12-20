namespace BlunderKind.Application;

public sealed record SpacedReviewSchedule(double EaseFactor, int IntervalDays, int Repetitions, DateTimeOffset DueAt)
{
    public static SpacedReviewSchedule New(DateTimeOffset now) => new(2.5, 0, 0, now);
}
