using MolaHatirlatici.Core;

namespace MolaHatirlatici.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MolaHatirlaticiTests", Guid.NewGuid().ToString("N"));

    private string SettingsPath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Default_HasEnabledTwentyMinuteEyeReminder()
    {
        var settings = AppSettings.CreateDefault();

        var first = settings.Reminders[0];
        Assert.True(first.Enabled);
        Assert.Equal(ReminderKind.Interval, first.Kind);
        Assert.Equal(20, first.IntervalMinutes);
        Assert.Equal("20 saniye uzağa bakınız", first.Message);
        Assert.True(settings.ShowCorner);
        Assert.False(settings.ShowCenter);
        Assert.Equal(SoundMode.Windows, settings.Sound);
        Assert.True(settings.ResetAfterAway);
    }

    [Fact]
    public void Load_MissingFile_ReturnsNull()
    {
        Assert.Null(new SettingsStore(SettingsPath).Load());
    }

    [Fact]
    public void Load_CorruptFile_ReturnsNull()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(SettingsPath, "{ bozuk");

        Assert.Null(new SettingsStore(SettingsPath).Load());
    }

    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        var store = new SettingsStore(SettingsPath);
        var settings = AppSettings.CreateDefault();
        settings.ShowCenter = true;
        settings.Language = AppLanguage.English;
        settings.Sound = SoundMode.Custom;
        settings.CustomSoundPath = @"C:\Sesler\zil.mp3";
        settings.SnoozeMinutes = 10;
        settings.ResetAfterAway = false;
        settings.Reminders.Add(new Reminder { Kind = ReminderKind.Once, OnceAt = new DateTime(2026, 12, 1, 10, 30, 0), Message = "Toplantı" });

        store.Save(settings);
        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.True(loaded.ShowCorner);
        Assert.True(loaded.ShowCenter);
        Assert.Equal(AppLanguage.English, loaded.Language);
        Assert.Equal(SoundMode.Custom, loaded.Sound);
        Assert.Equal(@"C:\Sesler\zil.mp3", loaded.CustomSoundPath);
        Assert.Equal(10, loaded.SnoozeMinutes);
        Assert.False(loaded.ResetAfterAway);
        Assert.Equal(3, loaded.Reminders.Count);
        Assert.Equal(settings.Reminders[0].Id, loaded.Reminders[0].Id);
        Assert.Equal(new TimeOnly(15, 0), loaded.Reminders[1].DailyTime);
        Assert.Equal(new DateTime(2026, 12, 1, 10, 30, 0), loaded.Reminders[2].OnceAt);
        Assert.Equal("Toplantı", loaded.Reminders[2].Message);
    }

    [Fact]
    public void Normalize_FixesInvalidValues()
    {
        var duplicateId = Guid.NewGuid();
        var settings = new AppSettings
        {
            SnoozeMinutes = 0,
            ShowCorner = false,
            ShowCenter = false,
            CustomSoundPath = "  ",
            Reminders =
            [
                new Reminder { Id = duplicateId, IntervalMinutes = 0, Message = "   " },
                new Reminder { Id = duplicateId, IntervalMinutes = 99999, Message = new string('a', 500) },
            ],
        };

        settings.Normalize();

        Assert.Equal(AppSettings.MinSnoozeMinutes, settings.SnoozeMinutes);
        Assert.Null(settings.CustomSoundPath);
        Assert.True(settings.ShowCorner);
        Assert.Equal(Reminder.MinIntervalMinutes, settings.Reminders[0].IntervalMinutes);
        Assert.Equal(AppSettings.DefaultMessage, settings.Reminders[0].Message);
        Assert.Equal(Reminder.MaxIntervalMinutes, settings.Reminders[1].IntervalMinutes);
        Assert.Equal(Reminder.MaxMessageLength, settings.Reminders[1].Message.Length);
        Assert.NotEqual(settings.Reminders[0].Id, settings.Reminders[1].Id);
    }

    [Fact]
    public void Clone_IsDeep()
    {
        var settings = AppSettings.CreateDefault();

        var copy = settings.Clone();
        copy.Reminders[0].Message = "Değişti";

        Assert.Equal("20 saniye uzağa bakınız", settings.Reminders[0].Message);
    }

    [Fact]
    public void Default_InEnglish_UsesEnglishMessages()
    {
        using var _ = Lang.Use(AppLanguage.English);

        var settings = AppSettings.CreateDefault();

        Assert.Equal(AppLanguage.English, settings.Language);
        Assert.Equal("Look away for 20 seconds", settings.Reminders[0].Message);
    }

    [Fact]
    public void TranslateDefaultMessages_KeepsCustomMessages()
    {
        var settings = AppSettings.CreateDefault();
        settings.Reminders.Add(new Reminder { Message = "Kendi mesajım" });

        settings.TranslateDefaultMessages(AppLanguage.English);

        Assert.Equal("Look away for 20 seconds", settings.Reminders[0].Message);
        Assert.Equal("Stand up, stretch and drink some water", settings.Reminders[1].Message);
        Assert.Equal("Kendi mesajım", settings.Reminders[2].Message);

        settings.TranslateDefaultMessages(AppLanguage.Turkish);
        Assert.Equal("20 saniye uzağa bakınız", settings.Reminders[0].Message);
    }

    [Fact]
    public void Load_OldFileWithoutNewFields_UsesDefaults()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(SettingsPath, """{ "Display": "Center", "Reminders": [] }""");

        var loaded = new SettingsStore(SettingsPath).Load();

        Assert.NotNull(loaded);
        Assert.True(loaded.ShowCorner);
        Assert.Null(loaded.Language);
    }
}
