using MolaHatirlatici.Core;

namespace MolaHatirlatici.Tests;

public class TextTests
{
    [Fact]
    public void Schedule_DescribesEachKind()
    {
        Assert.Equal("Her 20 dakikada bir", ReminderText.Schedule(new Reminder { Kind = ReminderKind.Interval, IntervalMinutes = 20 }));
        Assert.Equal("Her gün 09:05", ReminderText.Schedule(new Reminder { Kind = ReminderKind.Daily, DailyTime = new TimeOnly(9, 5) }));
        Assert.Equal(
            "01.12.2026 10:30 (bir kez)",
            ReminderText.Schedule(new Reminder { Kind = ReminderKind.Once, OnceAt = new DateTime(2026, 12, 1, 10, 30, 0) }));
    }

    [Theory]
    [InlineData(30, "1 dakikadan az")]
    [InlineData(60, "1 dk sonra")]
    [InlineData(61, "2 dk sonra")]
    [InlineData(20 * 60, "20 dk sonra")]
    [InlineData(65 * 60, "1 sa 5 dk sonra")]
    [InlineData(120 * 60, "2 sa sonra")]
    [InlineData(26 * 3600, "1 gün 2 sa sonra")]
    public void Remaining_FormatsDuration(int seconds, string expected)
    {
        Assert.Equal(expected, ReminderText.Remaining(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void Shorten_AddsEllipsisWhenTooLong()
    {
        Assert.Equal("kısa", ReminderText.Shorten("kısa", 10));
        Assert.Equal("uzun bir…", ReminderText.Shorten("uzun bir mesaj", 10));
        Assert.Equal("iki satır", ReminderText.Shorten("iki\nsatır", 20));
    }

    [Fact]
    public void English_SchedulesAndRemaining()
    {
        using var _ = Lang.Use(AppLanguage.English);

        Assert.Equal("Every 20 minutes", ReminderText.Schedule(new Reminder { Kind = ReminderKind.Interval, IntervalMinutes = 20 }));
        Assert.Equal("Daily at 09:05", ReminderText.Schedule(new Reminder { Kind = ReminderKind.Daily, DailyTime = new TimeOnly(9, 5) }));
        Assert.Equal(
            "2026-12-01 10:30 (once)",
            ReminderText.Schedule(new Reminder { Kind = ReminderKind.Once, OnceAt = new DateTime(2026, 12, 1, 10, 30, 0) }));
        Assert.Equal("in 1 h 5 min", ReminderText.Remaining(TimeSpan.FromMinutes(65)));
        Assert.Equal("less than a minute", ReminderText.Remaining(TimeSpan.FromSeconds(10)));
    }
}
