using System.Globalization;

namespace MolaHatirlatici.Core;

/// <summary>Menü ve ipucu metinleri için biçimlendirme (Türkçe / İngilizce).</summary>
public static class ReminderText
{
    public static string Schedule(Reminder reminder) => reminder.Kind switch
    {
        ReminderKind.Interval => Lang.T($"Her {reminder.IntervalMinutes} dakikada bir", $"Every {reminder.IntervalMinutes} minutes"),
        ReminderKind.Daily => Lang.T($"Her gün {Clock(reminder.DailyTime)}", $"Daily at {Clock(reminder.DailyTime)}"),
        _ => Lang.T($"{DateAndTime(reminder.OnceAt)} (bir kez)", $"{DateAndTime(reminder.OnceAt)} (once)"),
    };

    /// <summary>"3 dk sonra" / "in 3 min", "1 sa 5 dk sonra" / "in 1 h 5 min".</summary>
    public static string Remaining(TimeSpan remaining)
    {
        if (remaining < TimeSpan.FromMinutes(1))
        {
            return Lang.T("1 dakikadan az", "less than a minute");
        }

        int totalMinutes = (int)Math.Ceiling(remaining.TotalMinutes);
        int days = totalMinutes / (24 * 60);
        int hours = totalMinutes / 60 % 24;
        int minutes = totalMinutes % 60;

        var parts = new List<string>();
        if (days > 0)
        {
            parts.Add(Lang.T($"{days} gün", $"{days} d"));
        }

        if (hours > 0)
        {
            parts.Add(Lang.T($"{hours} sa", $"{hours} h"));
        }

        if (minutes > 0 && days == 0)
        {
            parts.Add(Lang.T($"{minutes} dk", $"{minutes} min"));
        }

        string text = string.Join(" ", parts);
        return Lang.T(text + " sonra", "in " + text);
    }

    public static string Shorten(string text, int maxLength)
    {
        text = text.ReplaceLineEndings(" ").Trim();
        return text.Length <= maxLength ? text : text[..(maxLength - 1)].TrimEnd() + "…";
    }

    private static string Clock(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Türkçede "01.12.2026 10:30", İngilizcede karışıklık olmasın diye "2026-12-01 10:30".</summary>
    private static string DateAndTime(DateTime value) =>
        value.ToString(Lang.IsEnglish ? "yyyy-MM-dd HH:mm" : "dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
}
