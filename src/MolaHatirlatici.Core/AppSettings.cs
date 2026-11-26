using System.Text.Json.Serialization;

namespace MolaHatirlatici.Core;

/// <summary>Hatırlatmanın ekranda nasıl gösterileceği.</summary>
public enum DisplayMode
{
    /// <summary>Sağ altta, bildirim gibi.</summary>
    Corner,

    /// <summary>Ekranın ortasında pencere olarak.</summary>
    Center,
}

/// <summary>Hatırlatma geldiğinde çalınacak ses.</summary>
public enum SoundMode
{
    Windows,
    Custom,
    Silent,
}

/// <summary>Uygulamanın tüm ayarları; %APPDATA%\MolaHatirlatici\settings.json dosyasında saklanır.</summary>
public sealed class AppSettings
{
    public const string DefaultMessage = "Mola zamanı";
    public const int MinSnoozeMinutes = 1;
    public const int MaxSnoozeMinutes = 120;

    public List<Reminder> Reminders { get; set; } = [];
    public DisplayMode Display { get; set; } = DisplayMode.Corner;
    public SoundMode Sound { get; set; } = SoundMode.Windows;
    public string? CustomSoundPath { get; set; }
    public int SnoozeMinutes { get; set; } = 5;

    /// <summary>Uyku ya da kilit ekranından dönünce "her X dakikada bir" sayaçları sıfırdan başlasın mı?</summary>
    public bool ResetAfterAway { get; set; } = true;

    [JsonIgnore]
    public TimeSpan SnoozeDelay => TimeSpan.FromMinutes(SnoozeMinutes);

    /// <summary>İlk açılışta gelen ayarlar: 20-20-20 kuralına göre göz molası.</summary>
    public static AppSettings CreateDefault() => new()
    {
        Reminders =
        [
            new Reminder
            {
                Kind = ReminderKind.Interval,
                IntervalMinutes = 20,
                Message = "20 saniye uzağa bakınız",
            },
            new Reminder
            {
                Enabled = false,
                Kind = ReminderKind.Daily,
                DailyTime = new TimeOnly(15, 0),
                Message = "Kalkın, biraz esneyin ve su için",
            },
        ],
    };

    public AppSettings Clone()
    {
        var copy = (AppSettings)MemberwiseClone();
        copy.Reminders = Reminders.Select(r => r.Clone()).ToList();
        return copy;
    }

    /// <summary>Elle düzenlenmiş ya da bozuk dosyadan gelen değerleri geçerli aralığa çeker.</summary>
    public void Normalize()
    {
        Reminders ??= [];
        Reminders.RemoveAll(r => r is null);

        var seen = new HashSet<Guid>();
        foreach (var reminder in Reminders)
        {
            if (reminder.Id == Guid.Empty || !seen.Add(reminder.Id))
            {
                reminder.Id = Guid.NewGuid();
                seen.Add(reminder.Id);
            }

            if (!Enum.IsDefined(reminder.Kind))
            {
                reminder.Kind = ReminderKind.Interval;
            }

            reminder.IntervalMinutes = Math.Clamp(reminder.IntervalMinutes, Reminder.MinIntervalMinutes, Reminder.MaxIntervalMinutes);
            reminder.OnceAt = TrimSeconds(reminder.OnceAt);

            string message = (reminder.Message ?? string.Empty).Trim();
            if (message.Length == 0)
            {
                message = DefaultMessage;
            }

            reminder.Message = message.Length > Reminder.MaxMessageLength ? message[..Reminder.MaxMessageLength] : message;
        }

        if (!Enum.IsDefined(Display))
        {
            Display = DisplayMode.Corner;
        }

        if (!Enum.IsDefined(Sound))
        {
            Sound = SoundMode.Windows;
        }

        SnoozeMinutes = Math.Clamp(SnoozeMinutes, MinSnoozeMinutes, MaxSnoozeMinutes);
        CustomSoundPath = string.IsNullOrWhiteSpace(CustomSoundPath) ? null : CustomSoundPath.Trim();
    }

    public static DateTime TrimSeconds(DateTime value) =>
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, value.Kind);
}
