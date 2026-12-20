using BlunderKind.Application;

namespace BlunderKind.Training;

public static class SpacedReviewScheduler
{
    public static SpacedReviewSchedule Schedule(SpacedReviewSchedule current, bool recalled, DateTimeOffset now)
    {
        int quality = recalled ? 5 : 2;
        int error = 5 - quality;
        double ease = Math.Max(1.3, current.EaseFactor + 0.1 - error * (0.08 + error * 0.02));
        if (!recalled)
            return new(ease, 0, 0, now.AddMinutes(10));

        int days = current.Repetitions switch
        {
            0 => 1,
            1 => 6,
            _ => (int)Math.Clamp(Math.Round(current.IntervalDays * current.EaseFactor, MidpointRounding.AwayFromZero), 1, 36500)
        };
        return new(ease, days, current.Repetitions + 1, now.AddDays(days));
    }
}
