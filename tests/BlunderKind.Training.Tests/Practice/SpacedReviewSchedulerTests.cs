using BlunderKind.Application;
using Xunit;

namespace BlunderKind.Training.Tests;

public sealed class SpacedReviewSchedulerTests
{
    [Fact]
    public void Schedule_RecallExtendsIntervalsAndLapseResetsThem()
    {
        DateTimeOffset now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        SpacedReviewSchedule initial = SpacedReviewSchedule.New(now);
        SpacedReviewSchedule first = SpacedReviewScheduler.Schedule(initial, true, now);
        Assert.Equal(new(2.6, 1, 1, now.AddDays(1)), first);

        SpacedReviewSchedule second = SpacedReviewScheduler.Schedule(first, true, first.DueAt);
        Assert.Equal(6, second.IntervalDays);
        Assert.Equal(now.AddDays(7), second.DueAt);
        SpacedReviewSchedule third = SpacedReviewScheduler.Schedule(second, true, second.DueAt);
        Assert.Equal(16, third.IntervalDays);

        SpacedReviewSchedule lapse = SpacedReviewScheduler.Schedule(third, false, third.DueAt);
        Assert.Equal(0, lapse.Repetitions);
        Assert.Equal(0, lapse.IntervalDays);
        Assert.True(lapse.EaseFactor < third.EaseFactor);
        Assert.Equal(third.DueAt.AddMinutes(10), lapse.DueAt);
        Assert.Equal(1, SpacedReviewScheduler.Schedule(lapse, true, lapse.DueAt).IntervalDays);
    }
}
