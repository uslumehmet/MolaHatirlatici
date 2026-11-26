using MolaHatirlatici.Core;

namespace MolaHatirlatici.Tests;

public class ReminderEngineTests
{
    private static readonly DateTime Start = new(2026, 11, 26, 9, 0, 0);

    private static Reminder Interval(int minutes) => new() { Kind = ReminderKind.Interval, IntervalMinutes = minutes, Message = "Uzağa bak" };

    private static Reminder Daily(int hour, int minute) => new() { Kind = ReminderKind.Daily, DailyTime = new TimeOnly(hour, minute), Message = "Su iç" };

    private static Reminder Once(DateTime at) => new() { Kind = ReminderKind.Once, OnceAt = at, Message = "Toplantı" };

    [Fact]
    public void Interval_FiresAfterIntervalAndRepeats()
    {
        var reminder = Interval(20);
        var engine = new ReminderEngine([reminder], Start);

        Assert.Empty(engine.Tick(Start.AddMinutes(19)).Due);
        Assert.Single(engine.Tick(Start.AddMinutes(20)).Due);
        Assert.Empty(engine.Tick(Start.AddMinutes(21)).Due);
        Assert.Equal(Start.AddMinutes(40), engine.NextDue(reminder.Id));
        Assert.Single(engine.Tick(Start.AddMinutes(40)).Due);
    }

    [Fact]
    public void Interval_LongOverdue_FiresOnceThenRestartsFromNow()
    {
        var reminder = Interval(20);
        var engine = new ReminderEngine([reminder], Start);

        var later = Start.AddHours(3);
        Assert.Single(engine.Tick(later).Due);
        Assert.Equal(later.AddMinutes(20), engine.NextDue(reminder.Id));
    }

    [Fact]
    public void Daily_FiresAtTimeThenNextDay()
    {
        var reminder = Daily(15, 0);
        var engine = new ReminderEngine([reminder], Start);

        Assert.Equal(Start.Date.AddHours(15), engine.NextDue(reminder.Id));
        Assert.Single(engine.Tick(Start.Date.AddHours(15)).Due);
        Assert.Equal(Start.Date.AddDays(1).AddHours(15), engine.NextDue(reminder.Id));
    }

    [Fact]
    public void Daily_TimeAlreadyPassedToday_StartsTomorrow()
    {
        var reminder = Daily(8, 30);
        var engine = new ReminderEngine([reminder], Start);

        Assert.Equal(Start.Date.AddDays(1).AddHours(8).AddMinutes(30), engine.NextDue(reminder.Id));
    }

    [Fact]
    public void Daily_SlightlyLate_StillFires()
    {
        var reminder = Daily(15, 0);
        var engine = new ReminderEngine([reminder], Start);

        Assert.Single(engine.Tick(Start.Date.AddHours(15).AddMinutes(3)).Due);
    }

    [Fact]
    public void Daily_MissedWhileAsleep_IsSkippedAndRescheduled()
    {
        var reminder = Daily(15, 0);
        var engine = new ReminderEngine([reminder], Start);

        var result = engine.Tick(Start.Date.AddHours(18));

        Assert.Empty(result.Due);
        Assert.Empty(result.Finished);
        Assert.Equal(Start.Date.AddDays(1).AddHours(15), engine.NextDue(reminder.Id));
    }

    [Fact]
    public void Once_FiresAndFinishes()
    {
        var reminder = Once(Start.AddHours(1));
        var engine = new ReminderEngine([reminder], Start);

        var result = engine.Tick(Start.AddHours(1));

        Assert.Single(result.Due);
        Assert.Equal([reminder.Id], result.Finished);
        Assert.Null(engine.NextDue(reminder.Id));
        Assert.Equal(TickResult.Empty, engine.Tick(Start.AddHours(2)));
    }

    [Fact]
    public void Once_InThePast_IsNotScheduled()
    {
        var reminder = Once(Start.AddMinutes(-1));
        var engine = new ReminderEngine([reminder], Start);

        Assert.Null(engine.NextDue(reminder.Id));
        Assert.Empty(engine.Tick(Start).Due);
    }

    [Fact]
    public void Once_MissedLongAgo_FinishesWithoutFiring()
    {
        var reminder = Once(Start.AddHours(1));
        var engine = new ReminderEngine([reminder], Start);

        var result = engine.Tick(Start.AddHours(5));

        Assert.Empty(result.Due);
        Assert.Equal([reminder.Id], result.Finished);
    }

    [Fact]
    public void Disabled_NeverFires()
    {
        var reminder = Interval(1);
        reminder.Enabled = false;
        var engine = new ReminderEngine([reminder], Start);

        Assert.Empty(engine.Tick(Start.AddHours(1)).Due);
        Assert.Null(engine.NextUpcoming());
    }

    [Fact]
    public void Snooze_FiresAgainAfterDelay_AndIntervalRestartsFromThere()
    {
        var reminder = Interval(20);
        var engine = new ReminderEngine([reminder], Start);
        var fired = Start.AddMinutes(20);
        engine.Tick(fired);

        engine.Snooze(reminder.Id, TimeSpan.FromMinutes(5), fired);

        Assert.Empty(engine.Tick(fired.AddMinutes(4)).Due);
        Assert.Single(engine.Tick(fired.AddMinutes(5)).Due);
        Assert.Equal(fired.AddMinutes(25), engine.NextDue(reminder.Id));
    }

    [Fact]
    public void Snooze_WorksForFinishedOnceReminder()
    {
        var reminder = Once(Start.AddHours(1));
        var engine = new ReminderEngine([reminder], Start);
        engine.Tick(Start.AddHours(1));

        // Uygulama bitmiş tek seferlik hatırlatmayı hemen kapatır; kullanıcı ondan sonra "Ertele"ye basar.
        var disabled = reminder.Clone();
        disabled.Enabled = false;
        engine.Update([disabled], Start.AddHours(1));
        engine.Snooze(reminder.Id, TimeSpan.FromMinutes(5), Start.AddHours(1));
        engine.Update([disabled], Start.AddHours(1).AddMinutes(1));

        Assert.Single(engine.Tick(Start.AddHours(1).AddMinutes(5)).Due);
    }

    [Fact]
    public void ResetIntervals_RestartsIntervalCountersOnly()
    {
        var interval = Interval(20);
        var daily = Daily(15, 0);
        var engine = new ReminderEngine([interval, daily], Start);

        var back = Start.AddMinutes(15);
        engine.ResetIntervals(back);

        Assert.Equal(back.AddMinutes(20), engine.NextDue(interval.Id));
        Assert.Equal(Start.Date.AddHours(15), engine.NextDue(daily.Id));
    }

    [Fact]
    public void Update_MessageChange_KeepsCountdown()
    {
        var reminder = Interval(20);
        var engine = new ReminderEngine([reminder], Start);

        var edited = reminder.Clone();
        edited.Message = "Yeni mesaj";
        engine.Update([edited], Start.AddMinutes(10));

        Assert.Equal(Start.AddMinutes(20), engine.NextDue(reminder.Id));
        Assert.Equal("Yeni mesaj", Assert.Single(engine.Tick(Start.AddMinutes(20)).Due).Message);
    }

    [Fact]
    public void Update_IntervalChange_RestartsFromNow()
    {
        var reminder = Interval(20);
        var engine = new ReminderEngine([reminder], Start);

        var edited = reminder.Clone();
        edited.IntervalMinutes = 30;
        engine.Update([edited], Start.AddMinutes(10));

        Assert.Equal(Start.AddMinutes(40), engine.NextDue(reminder.Id));
    }

    [Fact]
    public void Update_DisablingReminder_CancelsSnooze()
    {
        var reminder = Interval(20);
        var engine = new ReminderEngine([reminder], Start);
        engine.Tick(Start.AddMinutes(20));
        engine.Snooze(reminder.Id, TimeSpan.FromMinutes(5), Start.AddMinutes(20));

        var disabled = reminder.Clone();
        disabled.Enabled = false;
        engine.Update([disabled], Start.AddMinutes(21));

        Assert.Empty(engine.Tick(Start.AddMinutes(30)).Due);
    }

    [Fact]
    public void NextUpcoming_ReturnsEarliest()
    {
        var interval = Interval(20);
        var daily = Daily(9, 10);
        var engine = new ReminderEngine([interval, daily], Start);

        var next = engine.NextUpcoming();

        Assert.NotNull(next);
        Assert.Equal(daily.Id, next.Value.Reminder.Id);
        Assert.Equal(Start.AddMinutes(10), next.Value.Due);
    }

    [Theory]
    [InlineData(14, 59, 15, 0, 0)]
    [InlineData(15, 0, 15, 0, 1)]
    [InlineData(23, 30, 0, 15, 1)]
    public void NextDaily_IsStrictlyAfter(int nowHour, int nowMinute, int hour, int minute, int dayOffset)
    {
        var now = new DateTime(2026, 11, 26, nowHour, nowMinute, 0);

        var next = ReminderEngine.NextDaily(new TimeOnly(hour, minute), now);

        Assert.Equal(now.Date.AddDays(dayOffset).AddHours(hour).AddMinutes(minute), next);
    }
}
