using AetherSdr.Core.Engine;

namespace AetherSdr.Core.Tests;

public class RecordSchedulePolicyTests
{
    [Theory]
    [InlineData("00:00", 0)]
    [InlineData("9:05", 545)]
    [InlineData("20:00", 1200)]
    [InlineData("23:59", 1439)]
    [InlineData(" 07:30 ", 450)]
    public void TryParseTime_Accepts24HourTimes(string text, int expectedMinutes)
    {
        Assert.True(RecordSchedulePolicy.TryParseTime(text, out var minutes));
        Assert.Equal(expectedMinutes, minutes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("24:00")]
    [InlineData("20:60")]
    [InlineData("-1:00")]
    [InlineData("2000")]
    [InlineData("20:0")]
    [InlineData("20:00:00")]
    [InlineData("abc")]
    public void TryParseTime_RejectsInvalidTimes(string? text)
    {
        Assert.False(RecordSchedulePolicy.TryParseTime(text, out _));
    }

    [Fact]
    public void FormatTime_ProducesZeroPaddedHoursAndMinutes()
    {
        Assert.Equal("00:00", RecordSchedulePolicy.FormatTime(0));
        Assert.Equal("02:05", RecordSchedulePolicy.FormatTime(125));
        Assert.Equal("23:59", RecordSchedulePolicy.FormatTime(1439));
        Assert.Equal("00:00", RecordSchedulePolicy.FormatTime(-20));
        Assert.Equal("23:59", RecordSchedulePolicy.FormatTime(5000));
    }

    [Fact]
    public void TryValidateTimes_RejectsInvalidStartStopAndEqualTimes()
    {
        Assert.True(RecordSchedulePolicy.TryValidateTimes("20:00", "21:00", out var start, out var stop, out var error));
        Assert.Equal(1200, start);
        Assert.Equal(1260, stop);
        Assert.Equal(string.Empty, error);

        Assert.False(RecordSchedulePolicy.TryValidateTimes("25:00", "21:00", out _, out _, out var startError));
        Assert.Contains("Start time", startError);
        Assert.False(RecordSchedulePolicy.TryValidateTimes("20:00", "21:60", out _, out _, out var stopError));
        Assert.Contains("Stop time", stopError);
        Assert.False(RecordSchedulePolicy.TryValidateTimes("20:00", "20:00", out _, out _, out var equalError));
        Assert.Contains("must be different", equalError);
    }

    [Fact]
    public void NormalizeTimes_FallsBackToDefaultsWhenInvalid()
    {
        Assert.True(RecordSchedulePolicy.NormalizeTimes("06:30", "07:45", out var start, out var stop));
        Assert.Equal(390, start);
        Assert.Equal(465, stop);

        Assert.False(RecordSchedulePolicy.NormalizeTimes("bad", "07:45", out start, out stop));
        Assert.Equal(RecordSchedulePolicy.DefaultStartMinutes, start);
        Assert.Equal(RecordSchedulePolicy.DefaultStopMinutes, stop);
    }

    [Fact]
    public void IsInWindow_HandlesDaytimeAndOvernightWindows()
    {
        var dayStart = 9 * 60;
        var dayStop = 17 * 60;
        Assert.False(RecordSchedulePolicy.IsInWindow(dayStart, dayStop, new DateTime(2026, 12, 31, 8, 59, 0)));
        Assert.True(RecordSchedulePolicy.IsInWindow(dayStart, dayStop, new DateTime(2026, 12, 31, 9, 0, 0)));
        Assert.True(RecordSchedulePolicy.IsInWindow(dayStart, dayStop, new DateTime(2026, 12, 31, 16, 59, 0)));
        Assert.False(RecordSchedulePolicy.IsInWindow(dayStart, dayStop, new DateTime(2026, 12, 31, 17, 0, 0)));

        var nightStart = 23 * 60;
        var nightStop = 1 * 60;
        Assert.False(RecordSchedulePolicy.IsInWindow(nightStart, nightStop, new DateTime(2026, 12, 31, 22, 59, 0)));
        Assert.True(RecordSchedulePolicy.IsInWindow(nightStart, nightStop, new DateTime(2026, 12, 31, 23, 0, 0)));
        Assert.True(RecordSchedulePolicy.IsInWindow(nightStart, nightStop, new DateTime(2026, 12, 31, 0, 30, 0)));
        Assert.True(RecordSchedulePolicy.IsInWindow(nightStart, nightStop, new DateTime(2026, 12, 31, 0, 59, 0)));
        Assert.False(RecordSchedulePolicy.IsInWindow(nightStart, nightStop, new DateTime(2026, 12, 31, 1, 0, 0)));
        Assert.False(RecordSchedulePolicy.IsInWindow(1200, 1200, new DateTime(2026, 12, 31, 12, 0, 0)));
    }

    [Fact]
    public void NextStart_ReturnsTodayBeforeStartAndTomorrowAfter()
    {
        Assert.Equal(new DateTime(2026, 12, 31, 20, 0, 0), RecordSchedulePolicy.NextStart(1200, new DateTime(2026, 12, 31, 19, 59, 0)));
        Assert.Equal(new DateTime(2027, 1, 1, 20, 0, 0), RecordSchedulePolicy.NextStart(1200, new DateTime(2026, 12, 31, 20, 0, 0)));
        Assert.Equal(new DateTime(2027, 1, 1, 20, 0, 0), RecordSchedulePolicy.NextStart(1200, new DateTime(2026, 12, 31, 21, 0, 0)));
    }

    [Fact]
    public void FormatHint_DescribesScheduleStates()
    {
        Assert.Equal("Schedule off · enter start and stop times in 24-hour HH:mm.",
            RecordSchedulePolicy.FormatHint(false, 1200, 1260, false, false, false, new DateTime(2026, 12, 31, 19, 0, 0)));
        Assert.Equal("Daily recording 20:00-21:00 · next start today 20:00.",
            RecordSchedulePolicy.FormatHint(true, 1200, 1260, false, false, false, new DateTime(2026, 12, 31, 19, 0, 0)));
        Assert.Equal("Daily recording 20:00-21:00 · next start tomorrow 20:00.",
            RecordSchedulePolicy.FormatHint(true, 1200, 1260, false, false, false, new DateTime(2026, 12, 31, 21, 0, 0)));
        Assert.Equal("Scheduled recording active · stops at 21:00.",
            RecordSchedulePolicy.FormatHint(true, 1200, 1260, true, true, true, new DateTime(2026, 12, 31, 20, 30, 0)));
        Assert.Equal("Schedule active · manual recording in progress · stops at 21:00.",
            RecordSchedulePolicy.FormatHint(true, 1200, 1260, false, true, true, new DateTime(2026, 12, 31, 20, 30, 0)));
        Assert.Equal("Schedule active · recording not active · stops at 21:00.",
            RecordSchedulePolicy.FormatHint(true, 1200, 1260, false, true, false, new DateTime(2026, 12, 31, 20, 30, 0)));
    }

    [Fact]
    public void NextAction_StartsAndStopsScheduledSessionsOnly()
    {
        var inWindow = new DateTime(2026, 12, 31, 20, 30, 0);
        var beforeWindow = new DateTime(2026, 12, 31, 19, 30, 0);
        var atStop = new DateTime(2026, 12, 31, 21, 0, 0);

        Assert.Equal(RecordScheduleAction.None,
            RecordSchedulePolicy.NextAction(false, false, false, false, 1200, 1260, beforeWindow));
        Assert.Equal(RecordScheduleAction.Stop,
            RecordSchedulePolicy.NextAction(false, true, true, true, 1200, 1260, inWindow));
        Assert.Equal(RecordScheduleAction.Start,
            RecordSchedulePolicy.NextAction(true, false, false, false, 1200, 1260, inWindow));
        Assert.Equal(RecordScheduleAction.None,
            RecordSchedulePolicy.NextAction(true, false, false, true, 1200, 1260, inWindow));
        Assert.Equal(RecordScheduleAction.None,
            RecordSchedulePolicy.NextAction(true, true, true, true, 1200, 1260, inWindow));
        Assert.Equal(RecordScheduleAction.Stop,
            RecordSchedulePolicy.NextAction(true, true, true, true, 1200, 1260, atStop));
        Assert.Equal(RecordScheduleAction.None,
            RecordSchedulePolicy.NextAction(true, true, false, true, 1200, 1260, atStop));
        Assert.Equal(RecordScheduleAction.Stop,
            RecordSchedulePolicy.NextAction(true, false, true, true, 1200, 1260, atStop));

        Assert.Equal(RecordScheduleAction.Start,
            RecordSchedulePolicy.NextAction(true, false, false, false, 1380, 60, new DateTime(2026, 12, 31, 23, 0, 0)));
        Assert.Equal(RecordScheduleAction.None,
            RecordSchedulePolicy.NextAction(true, true, true, true, 1380, 60, new DateTime(2026, 12, 31, 0, 30, 0)));
        Assert.Equal(RecordScheduleAction.Stop,
            RecordSchedulePolicy.NextAction(true, true, true, true, 1380, 60, new DateTime(2026, 12, 31, 1, 0, 0)));
    }
}
