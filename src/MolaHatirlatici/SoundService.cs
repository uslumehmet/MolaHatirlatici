using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using MolaHatirlatici.Core;

namespace MolaHatirlatici;

/// <summary>
/// Hatırlatma sesini çalar. WAV dosyaları çalınmadan önce <see cref="WavLoudness"/> ile yükseltilir
/// (Windows'un hazır sesleri çok kısık kaydedilmiş). Diğer biçimler (.mp3, .wma) Windows'un MCI
/// arabirimiyle çalınır; böylece ek kütüphane gerekmez.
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

    private SoundPlayer? _player;
    private MemoryStream? _playerStream;
    private bool _mciOpen;

    /// <param name="volumePercent">10–100.</param>
    public void Play(SoundMode mode, string? customPath, int volumePercent)
    {
        Stop();
        double volume = Math.Clamp(volumePercent, 0, 100) / 100.0;
        switch (mode)
        {
            case SoundMode.Silent:
                return;

            case SoundMode.Custom when customPath is not null && File.Exists(customPath) && TryPlayFile(customPath, volume):
                return;

            default:
                // Özel ses bulunamazsa (dosya silinmiş/taşınmış) hatırlatma sessiz kalmasın.
                if (!TryPlayWav(WindowsNotifySound, volume))
                {
                    SystemSounds.Asterisk.Play();
                }

                return;
        }
    }

    /// <summary>Uzun bir ses dosyasını, hatırlatma kapatıldığında susturur.</summary>
    public void Stop()
    {
        _player?.Stop();
        _player?.Dispose();
        _player = null;
        _playerStream?.Dispose();
        _playerStream = null;

        if (_mciOpen)
        {
            mciSendString($"close {Alias}", null, 0, IntPtr.Zero);
            _mciOpen = false;
        }
    }

    private bool TryPlayFile(string path, double volume) =>
        Path.GetExtension(path).Equals(".wav", StringComparison.OrdinalIgnoreCase) && TryPlayWav(path, volume)
        || TryPlayWithMci(path, volume);

    private bool TryPlayWav(string path, double volume)
    {
        try
        {
            if (!File.Exists(path))
            {
                return false;
            }

            _playerStream = new MemoryStream(WavLoudness.Normalize(File.ReadAllBytes(path), volume));
            _player = new SoundPlayer(_playerStream);
            _player.Play();
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or TimeoutException)
        {
            Stop();
            return false;
        }
    }

    private bool TryPlayWithMci(string path, double volume)
    {
        if (mciSendString($"open \"{path}\" type mpegvideo alias {Alias}", null, 0, IntPtr.Zero) != 0)
        {
            return false;
        }

        _mciOpen = true;
        mciSendString($"setaudio {Alias} volume to {(int)Math.Round(volume * 1000)}", null, 0, IntPtr.Zero);
        if (mciSendString($"play {Alias}", null, 0, IntPtr.Zero) == 0)
        {
            return true;
        }

        Stop();
        return false;
    }

    public void Dispose() => Stop();

    [DllImport("winmm.dll", EntryPoint = "mciSendStringW", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, StringBuilder? returnValue, int returnLength, IntPtr callbackWindow);
}
