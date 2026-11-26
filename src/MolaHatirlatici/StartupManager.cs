using Microsoft.Win32;

namespace MolaHatirlatici;

/// <summary>"Windows ile başlat" ayarını kullanıcının Run kayıt anahtarıyla yönetir.</summary>
internal static class StartupManager
{
    /// <summary>Otomatik başlatmada pencere açılmadan doğrudan tepsiye gitmek için.</summary>
    public const string TrayArgument = "--tray";

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MolaHatirlatici";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(ValueName) is string;
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
        if (enabled)
        {
            key.SetValue(ValueName, BuildCommand());
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    /// <summary>Hata durumunda false döner; çağıran kullanıcıya bildirebilir.</summary>
    public static bool TrySetEnabled(bool enabled, out string? error)
    {
        try
        {
            SetEnabled(enabled);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Uygulama başka klasöre taşındıysa kayıttaki yolu günceller.</summary>
    public static void TryRefreshPath()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key?.GetValue(ValueName) is not string current)
            {
                return;
            }

            string command = BuildCommand();
            if (!string.Equals(current, command, StringComparison.OrdinalIgnoreCase))
            {
                key.SetValue(ValueName, command);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            // Kritik değil: kayıt güncellenemezse eski yol kullanılmaya devam eder.
        }
    }

    private static string BuildCommand()
    {
        string exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        return $"\"{exePath}\" {TrayArgument}";
    }
}
