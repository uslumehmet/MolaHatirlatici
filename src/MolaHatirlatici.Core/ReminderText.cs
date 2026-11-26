using System.Globalization;

namespace MolaHatirlatici.Core;

/// <summary>Menü ve ipucu metinleri için Türkçe biçimlendirme.</summary>
public static class ReminderText
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static string Schedule(Reminder reminder) => reminder.Kind switch
    {
        ReminderKind.Interval => $"Her {reminder.IntervalMinutes} dakikada bir",
        ReminderKind.Daily => $"Her gün {reminder.DailyTime.ToString("HH:mm", Turkish)}",
        _ => $"{reminder.OnceAt.ToString("dd.MM.yyyy HH:mm", Turkish)} (bir kez)",
    };

    /// <summary>"3 dk sonra", "1 sa 5 dk sonra", "1 dakikadan az" gibi kalan süre.</summary>
    public static string Remaining(TimeSpan remaining)
    {
        if (remaining < TimeSpan.FromMinutes(1))
        {
            return "1 dakikadan az";
        }

        int totalMinutes = (int)Math.Ceiling(remaining.TotalMinutes);
        int days = totalMinutes / (24 * 60);
        int hours = totalMinutes / 60 % 24;
        int minutes = totalMinutes % 60;

        var parts = new List<string>();
        if (days > 0)
        {
            parts.Add($"{days} gün");
        }

        if (hours > 0)
        {
            parts.Add($"{hours} sa");
        }

        if (minutes > 0 && days == 0)
        {
            parts.Add($"{minutes} dk");
        }

        return string.Join(" ", parts) + " sonra";
    }

    public static string Shorten(string text, int maxLength)
    {
        text = text.ReplaceLineEndings(" ").Trim();
        return text.Length <= maxLength ? text : text[..(maxLength - 1)].TrimEnd() + "…";
    }
}
