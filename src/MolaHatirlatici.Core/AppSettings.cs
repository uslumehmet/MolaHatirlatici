using System.Text.Json.Serialization;

namespace MolaHatirlatici.Core;

/// <summary>Hatırlatma kartının biçimi.</summary>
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
    public const int MinSnoozeMinutes = 1;
    public const int MaxSnoozeMinutes = 120;
    public const int MinVolume = 10;
    public const int MaxVolume = 100;

    /// <summary>Varsayılan mesajlar ve iki dildeki karşılıkları. Dil değişince kullanıcı bunlara dokunmadıysa çevrilir.</summary>
    private static readonly (string Turkish, string English)[] DefaultTexts =
    [
        ("Mola zamanı", "Time for a break"),
        ("20 saniye uzağa bakınız", "Look away for 20 seconds"),
        ("Kalkın, biraz esneyin ve su için", "Stand up, stretch and drink some water"),
    ];

    public static string DefaultMessage => Lang.T(DefaultTexts[0].Turkish, DefaultTexts[0].English);

    public List<Reminder> Reminders { get; set; } = [];

    /// <summary>Sağ altta bildirim olarak göster.</summary>
    public bool ShowCorner { get; set; } = true;

    /// <summary>Ekranın ortasında pencere olarak göster. İkisi birden seçilebilir.</summary>
    public bool ShowCenter { get; set; }

    public SoundMode Sound { get; set; } = SoundMode.Windows;
    public string? CustomSoundPath { get; set; }

    /// <summary>Ses seviyesi, yüzde (10–100).</summary>
    public int Volume { get; set; } = MaxVolume;
    public int SnoozeMinutes { get; set; } = 5;

    /// <summary>Uyku ya da kilit ekranından dönünce "her X dakikada bir" sayaçları sıfırdan başlasın mı?</summary>
    public bool ResetAfterAway { get; set; } = true;

    /// <summary>Arayüz dili; boşsa ilk açılışta Windows'un diline göre seçilir.</summary>
    public AppLanguage? Language { get; set; }

    [JsonIgnore]
    public TimeSpan SnoozeDelay => TimeSpan.FromMinutes(SnoozeMinutes);

    /// <summary>İlk açılışta gelen ayarlar: 20-20-20 kuralına göre göz molası (o anki dilde).</summary>
    public static AppSettings CreateDefault() => new()
    {
        Language = Lang.Current,
        Reminders =
        [
            new Reminder
            {
                Kind = ReminderKind.Interval,
                IntervalMinutes = 20,
                Message = Lang.T(DefaultTexts[1].Turkish, DefaultTexts[1].English),
            },
            new Reminder
            {
                Enabled = false,
                Kind = ReminderKind.Daily,
                DailyTime = new TimeOnly(15, 0),
                Message = Lang.T(DefaultTexts[2].Turkish, DefaultTexts[2].English),
            },
        ],
    };

    /// <summary>Kullanıcının değiştirmediği varsayılan mesajları yeni dile çevirir; kendi yazdıklarına dokunmaz.</summary>
    public void TranslateDefaultMessages(AppLanguage to)
    {
        foreach (var reminder in Reminders)
        {
            foreach (var (turkish, english) in DefaultTexts)
            {
                if (reminder.Message == turkish || reminder.Message == english)
                {
                    reminder.Message = to == AppLanguage.English ? english : turkish;
                    break;
                }
            }
        }
    }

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

        if (!ShowCorner && !ShowCenter)
        {
            // Hiçbiri seçili değilse hatırlatma görünmez olurdu.
            ShowCorner = true;
        }

        if (!Enum.IsDefined(Sound))
        {
            Sound = SoundMode.Windows;
        }

        if (Language is { } language && !Enum.IsDefined(language))
        {
            Language = null;
        }

        SnoozeMinutes = Math.Clamp(SnoozeMinutes, MinSnoozeMinutes, MaxSnoozeMinutes);
        Volume = Math.Clamp(Volume, MinVolume, MaxVolume);
        CustomSoundPath = string.IsNullOrWhiteSpace(CustomSoundPath) ? null : CustomSoundPath.Trim();
    }

    public static DateTime TrimSeconds(DateTime value) =>
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, value.Kind);
}
