using FunkArr.Core.Configuration;
using FunkArr.Download.Scheduler;

namespace FunkArr.Download.Tests.Scheduler;

public sealed class TimeOnlyExtensionsBoundaryTests
{
    private static DownloadTimeSlot Slot(int startHour, int endHour) =>
        new() { Start = new TimeOnly(startHour, 0), End = new TimeOnly(endHour, 0) };

    [Fact]
    public void IsWithinSlot_equal_start_and_end_covers_whole_day()
    {
        var slot = Slot(8, 8);

        Assert.True(new TimeOnly(12, 0).IsWithinSlot(slot));
        Assert.True(new TimeOnly(8, 0).IsWithinSlot(slot));
        Assert.True(new TimeOnly(3, 0).IsWithinSlot(slot));
    }

    [Fact]
    public void IsWithinSlot_over_midnight_includes_start()
    {
        Assert.True(new TimeOnly(23, 0).IsWithinSlot(Slot(23, 2)));
    }

    [Fact]
    public void IsWithinSlot_over_midnight_excludes_end()
    {
        Assert.False(new TimeOnly(2, 0).IsWithinSlot(Slot(23, 2)));
    }

    [Fact]
    public void IsWithinSlot_over_midnight_includes_just_before_end_and_just_after_start()
    {
        var slot = Slot(23, 2);

        Assert.True(new TimeOnly(1, 59).IsWithinSlot(slot));
        Assert.True(new TimeOnly(23, 1).IsWithinSlot(slot));
        Assert.False(new TimeOnly(22, 59).IsWithinSlot(slot));
        Assert.False(new TimeOnly(12, 0).IsWithinSlot(slot));
    }

    [Fact]
    public void DelayUntil_target_later_today_returns_difference()
    {
        var delay = new TimeOnly(8, 0).DelayUntil(new TimeOnly(10, 30));

        Assert.Equal(TimeSpan.FromMinutes(150), delay);
    }

    [Fact]
    public void DelayUntil_target_equal_to_now_waits_full_day()
    {
        var delay = new TimeOnly(8, 0).DelayUntil(new TimeOnly(8, 0));

        Assert.Equal(TimeSpan.FromHours(24), delay);
    }

    [Fact]
    public void DelayUntil_target_earlier_wraps_to_next_day()
    {
        var delay = new TimeOnly(10, 0).DelayUntil(new TimeOnly(8, 0));

        Assert.Equal(TimeSpan.FromHours(22), delay);
    }

    [Fact]
    public void DelayUntil_target_one_minute_earlier_wraps_almost_full_day()
    {
        var delay = new TimeOnly(10, 0).DelayUntil(new TimeOnly(9, 59));

        Assert.Equal(TimeSpan.FromHours(24) - TimeSpan.FromMinutes(1), delay);
    }

    [Fact]
    public void DelayUntilNextWindow_start_equal_to_now_waits_full_day()
    {
        var delay = new TimeOnly(8, 0).DelayUntilNextWindow([Slot(8, 17)]);

        Assert.Equal(TimeSpan.FromHours(24), delay);
    }
}
