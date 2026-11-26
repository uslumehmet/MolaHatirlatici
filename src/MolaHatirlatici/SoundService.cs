using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using MolaHatirlatici.Core;

namespace MolaHatirlatici;

/// <summary>
/// Hatırlatma sesini çalar. Özel sesler Windows'un MCI arabirimiyle çalınır; böylece ek kütüphane
/// gerekmeden hem .wav hem .mp3 dosyaları desteklenir.
/// </summary>
internal sealed class SoundService : IDisposable
{
    public static string FileFilter => Lang.T(
        "Ses dosyaları (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma|Tüm dosyalar (*.*)|*.*",
        "Sound files (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma|All files (*.*)|*.*");

    private const string Alias = "molahatirlatici";

    private static readonly string WindowsNotifySound = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        "Media",
        "Windows Notify System Generic.wav");

    private SoundPlayer? _windowsPlayer;
    private bool _customOpen;

    public void Play(SoundMode mode, string? customPath)
    {
        switch (mode)
        {
            case SoundMode.Silent:
                return;

            case SoundMode.Custom when customPath is not null && File.Exists(customPath) && TryPlayFile(customPath):
                return;

            default:
                // Özel ses bulunamazsa (dosya silinmiş/taşınmış) hatırlatma sessiz kalmasın.
                PlayWindowsSound();
                return;
        }
    }

    /// <summary>Uzun bir özel ses dosyasını, hatırlatma kapatıldığında susturur.</summary>
    public void Stop()
    {
        if (_customOpen)
        {
            mciSendString($"close {Alias}", null, 0, IntPtr.Zero);
            _customOpen = false;
        }
    }

    private bool TryPlayFile(string path)
    {
        Stop();
        if (mciSendString($"open \"{path}\" type mpegvideo alias {Alias}", null, 0, IntPtr.Zero) != 0)
        {
            return false;
        }

        _customOpen = true;
        if (mciSendString($"play {Alias}", null, 0, IntPtr.Zero) == 0)
        {
            return true;
        }

        Stop();
        return false;
    }

    private void PlayWindowsSound()
    {
        try
        {
            if (File.Exists(WindowsNotifySound))
            {
                _windowsPlayer ??= new SoundPlayer(WindowsNotifySound);
                _windowsPlayer.Play();
                return;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException)
        {
            // Aşağıdaki sistem sesine düş.
        }

        SystemSounds.Asterisk.Play();
    }

    public void Dispose()
    {
        Stop();
        _windowsPlayer?.Dispose();
    }

    [DllImport("winmm.dll", EntryPoint = "mciSendStringW", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, StringBuilder? returnValue, int returnLength, IntPtr callbackWindow);
}
