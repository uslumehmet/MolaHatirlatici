using System.Text.Json.Serialization;

namespace MolaHatirlatici.Core;

/// <summary>Hatırlatmanın ne zaman tetikleneceği.</summary>
public enum ReminderKind
{
    /// <summary>Her X dakikada bir.</summary>
    Interval,

    /// <summary>Her gün belirli bir saatte.</summary>
    Daily,

    /// <summary>Yalnızca bir kez, belirli bir tarih ve saatte.</summary>
    Once,
}

/// <summary>Kullanıcının tanımladığı tek bir hatırlatma.</summary>
public sealed class Reminder
{
    public const int MinIntervalMinutes = 1;
    public const int MaxIntervalMinutes = 24 * 60;
    public const int MaxMessageLength = 200;

    public Guid Id { get; set; } = Guid.NewGuid();
    public bool Enabled { get; set; } = true;
    public ReminderKind Kind { get; set; } = ReminderKind.Interval;
    public int IntervalMinutes { get; set; } = 20;
    public TimeOnly DailyTime { get; set; } = new(15, 0);
    public DateTime OnceAt { get; set; } = DateTime.Today.AddDays(1).AddHours(10);
    public string Message { get; set; } = string.Empty;

    [JsonIgnore]
    public TimeSpan Interval => TimeSpan.FromMinutes(IntervalMinutes);

    public Reminder Clone() => (Reminder)MemberwiseClone();

    /// <summary>Zamanlamayı belirleyen alanlar aynı mı? (Mesaj ve açık/kapalı durumu hariç.)</summary>
    public bool HasSameSchedule(Reminder other) =>
        Kind == other.Kind && Kind switch
        {
            ReminderKind.Interval => IntervalMinutes == other.IntervalMinutes,
            ReminderKind.Daily => DailyTime == other.DailyTime,
            _ => OnceAt == other.OnceAt,
        };
}
