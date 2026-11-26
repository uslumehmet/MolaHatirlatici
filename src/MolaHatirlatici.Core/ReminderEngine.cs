namespace MolaHatirlatici.Core;

/// <summary>Bir saniyelik adımda zamanı gelen hatırlatmalar ve artık bitmiş tek seferlik hatırlatmalar.</summary>
public sealed record TickResult(IReadOnlyList<Reminder> Due, IReadOnlyList<Guid> Finished)
{
    public static readonly TickResult Empty = new([], []);
}

/// <summary>
/// Hatırlatmaların bir sonraki zamanını hesaplar. Arayüzden bağımsızdır ve şimdiki zaman
/// her metoda parametre olarak verildiği için tamamen birim test edilebilir.
/// </summary>
public sealed class ReminderEngine
{
    /// <summary>
    /// "Her gün" ve "bir kez" hatırlatmaları bu süreden fazla geciktiyse (bilgisayar uykudaydı,
    /// ekran kilitliydi) gösterilmez; saatler önce geçmiş bir hatırlatma anlamsız olur.
    /// </summary>
    public static readonly TimeSpan MissedTolerance = TimeSpan.FromMinutes(5);

    private readonly Dictionary<Guid, DateTime> _next = [];
    private readonly Dictionary<Guid, DateTime> _snoozed = [];
    private List<Reminder> _reminders = [];

    public ReminderEngine(IEnumerable<Reminder> reminders, DateTime now) => Update(reminders, now);

    public IReadOnlyList<Reminder> Reminders => _reminders;

    /// <summary>
    /// Ayarlar değiştiğinde çağrılır. Zamanlaması değişmeyen hatırlatmalar (örneğin yalnızca mesajı
    /// değişen) kaldığı yerden devam eder; yeni ya da değişenler şimdiden itibaren yeniden hesaplanır.
    /// </summary>
    public void Update(IEnumerable<Reminder> reminders, DateTime now)
    {
        var previous = _reminders.ToDictionary(r => r.Id);
        _reminders = reminders.Select(r => r.Clone()).ToList();

        var next = new Dictionary<Guid, DateTime>();
        foreach (var reminder in _reminders)
        {
            previous.TryGetValue(reminder.Id, out var old);

            if (!reminder.Enabled)
            {
                // Kullanıcı açık bir hatırlatmayı kapattıysa bekleyen ertelemesi de iptal olur.
                if (old is { Enabled: true })
                {
                    _snoozed.Remove(reminder.Id);
                }

                continue;
            }

            if (old is { Enabled: true } && old.HasSameSchedule(reminder) && _next.TryGetValue(reminder.Id, out var kept))
            {
                next[reminder.Id] = kept;
            }
            else if (InitialDue(reminder, now) is { } due)
            {
                next[reminder.Id] = due;
            }
        }

        _next.Clear();
        foreach (var (id, due) in next)
        {
            _next[id] = due;
        }

        var ids = _reminders.Select(r => r.Id).ToHashSet();
        foreach (var id in _snoozed.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            _snoozed.Remove(id);
        }
    }

    public TickResult Tick(DateTime now)
    {
        List<Reminder>? due = null;
        List<Guid>? finished = null;

        foreach (var reminder in _reminders)
        {
            if (_snoozed.TryGetValue(reminder.Id, out var snoozedUntil))
            {
                if (now >= snoozedUntil)
                {
                    _snoozed.Remove(reminder.Id);
                    (due ??= []).Add(reminder);
                    if (reminder is { Enabled: true, Kind: ReminderKind.Interval })
                    {
                        _next[reminder.Id] = now + reminder.Interval;
                    }
                }

                continue;
            }

            if (!reminder.Enabled || !_next.TryGetValue(reminder.Id, out var dueAt) || now < dueAt)
            {
                continue;
            }

            bool missed = reminder.Kind != ReminderKind.Interval && now - dueAt > MissedTolerance;
            if (!missed)
            {
                (due ??= []).Add(reminder);
            }

            if (FollowingDue(reminder, now) is { } following)
            {
                _next[reminder.Id] = following;
            }
            else
            {
                _next.Remove(reminder.Id);
                (finished ??= []).Add(reminder.Id);
            }
        }

        return due is null && finished is null
            ? TickResult.Empty
            : new TickResult(due ?? [], finished ?? []);
    }

    /// <summary>Hatırlatmayı belirtilen süre sonra yeniden gösterir.</summary>
    public void Snooze(Guid id, TimeSpan delay, DateTime now)
    {
        var reminder = _reminders.FirstOrDefault(r => r.Id == id);
        if (reminder is null)
        {
            return;
        }

        _snoozed[id] = now + delay;
        if (reminder.Kind == ReminderKind.Interval)
        {
            // Ertelenen hatırlatma gösterildiğinde aralık oradan itibaren yeniden başlar.
            _next.Remove(id);
        }
    }

    /// <summary>"Her X dakikada bir" sayaçlarını şimdiden başlatır (uyku/kilit dönüşü, duraklatma bitişi).</summary>
    public void ResetIntervals(DateTime now)
    {
        foreach (var reminder in _reminders)
        {
            if (reminder is { Enabled: true, Kind: ReminderKind.Interval })
            {
                _snoozed.Remove(reminder.Id);
                _next[reminder.Id] = now + reminder.Interval;
            }
        }
    }

    public DateTime? NextDue(Guid id)
    {
        if (_snoozed.TryGetValue(id, out var snoozed))
        {
            return snoozed;
        }

        return _next.TryGetValue(id, out var next) ? next : null;
    }

    /// <summary>Sıradaki hatırlatma ve zamanı; hiç yoksa null.</summary>
    public (Reminder Reminder, DateTime Due)? NextUpcoming()
    {
        (Reminder Reminder, DateTime Due)? best = null;
        foreach (var reminder in _reminders)
        {
            if (NextDue(reminder.Id) is { } due && (best is null || due < best.Value.Due))
            {
                best = (reminder, due);
            }
        }

        return best;
    }

    private static DateTime? InitialDue(Reminder reminder, DateTime now) => reminder.Kind switch
    {
        ReminderKind.Interval => now + reminder.Interval,
        ReminderKind.Daily => NextDaily(reminder.DailyTime, now),
        _ => reminder.OnceAt > now ? reminder.OnceAt : null,
    };

    private static DateTime? FollowingDue(Reminder reminder, DateTime now) => reminder.Kind switch
    {
        ReminderKind.Interval => now + reminder.Interval,
        ReminderKind.Daily => NextDaily(reminder.DailyTime, now),
        _ => null,
    };

    /// <summary>Verilen andan sonraki ilk "saat HH:mm" zamanı.</summary>
    public static DateTime NextDaily(TimeOnly time, DateTime after)
    {
        var candidate = after.Date + time.ToTimeSpan();
        return candidate > after ? candidate : candidate.AddDays(1);
    }
}
