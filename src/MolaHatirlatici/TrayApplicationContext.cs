using Microsoft.Win32;
using MolaHatirlatici.Core;

namespace MolaHatirlatici;

/// <summary>
/// Bildirim alanındaki göz simgesini, sağ tık menüsünü ve her saniye çalışan
/// hatırlatma döngüsünü yönetir.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    internal const string AppName = "Mola Hatırlatıcı";
    private const int MaxTooltipLength = 127;

    /// <summary>İki adım arasında bundan uzun süre geçtiyse bilgisayar uykudan dönmüştür.</summary>
    private static readonly TimeSpan SleepGap = TimeSpan.FromSeconds(90);

    private static readonly string HideHintMarkerPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MolaHatirlatici",
        "tray-hint-shown");

    private readonly WindowsFormsSynchronizationContext _ui;
    private readonly SettingsStore _store = new();
    private readonly SoundService _sound = new();
    private readonly ReminderEngine _engine;
    private AppSettings _settings;

    private readonly Icon _activeIcon = IconFactory.CreateEyeIcon(IconFactory.ActiveColor);
    private readonly Icon _pausedIcon = IconFactory.CreateEyeIcon(IconFactory.PausedColor);

    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _menu;
    private readonly Font _boldMenuFont;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly ToolStripMenuItem _startupItem;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly EventWaitHandle _showEvent;
    private readonly RegisteredWaitHandle _showWait;

    private readonly Queue<Reminder> _queue = new();
    private ReminderPopup? _popup;
    private Guid? _popupReminderId;
    private SettingsForm? _settingsForm;
    private DateTime _lastTick;
    private bool _paused;
    private bool _away;
    private bool _exiting;

    public TrayApplicationContext(bool startHidden)
    {
        _ui = new WindowsFormsSynchronizationContext();

        var saved = _store.Load();
        bool isFirstRun = saved is null;
        _settings = saved ?? AppSettings.CreateDefault();
        if (isFirstRun)
        {
            _store.Save(_settings);
        }

        var now = DateTime.Now;
        _engine = new ReminderEngine(_settings.Reminders, now);
        _lastTick = now;

        _menu = new ContextMenuStrip();
        _boldMenuFont = new Font(_menu.Font, FontStyle.Bold);

        _statusItem = new ToolStripMenuItem { Enabled = false };
        _pauseItem = new ToolStripMenuItem("Hatırlatmaları duraklat", null, (_, _) => TogglePause());
        _startupItem = new ToolStripMenuItem("Windows ile başlat", null, (_, _) => ToggleStartup());
        var settingsItem = new ToolStripMenuItem("Ayarlar...", null, (_, _) => ShowSettings()) { Font = _boldMenuFont };
        var exitItem = new ToolStripMenuItem("Çıkış", null, (_, _) => ExitThread());

        _menu.Items.AddRange(new ToolStripItem[]
        {
            _statusItem,
            new ToolStripSeparator(),
            settingsItem,
            _pauseItem,
            new ToolStripSeparator(),
            _startupItem,
            exitItem,
        });
        _menu.Opening += (_, _) =>
        {
            _startupItem.Checked = StartupManager.IsEnabled();
            RefreshUi(DateTime.Now);
        };

        _trayIcon = new NotifyIcon
        {
            Icon = _activeIcon,
            Text = AppName,
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowSettings();
            }
        };

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (_, _) => OnTick();

        // İkinci kez açılmaya çalışıldığında ilk kopyanın ayarlar penceresini göster.
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
        _showWait = ThreadPool.RegisterWaitForSingleObject(
            _showEvent,
            (_, _) => _ui.Post(_ => ShowSettings(), null),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;

        if (isFirstRun)
        {
            // İlk açılışta otomatik başlatmayı aç: bilgisayar yeniden açıldığında simge tepside hazır olsun.
            StartupManager.TrySetEnabled(true, out _);
        }

        StartupManager.TryRefreshPath();

        _timer.Start();
        RefreshUi(now);

        if (!startHidden)
        {
            ShowSettings();
        }
    }

    private void OnTick()
    {
        var now = DateTime.Now;
        if (now - _lastTick > SleepGap)
        {
            // Zamanlayıcı uykudayken durur; uzun boşluk uykudan dönüldüğü anlamına gelir.
            OnBackFromAway(now);
        }

        _lastTick = now;

        if (!_paused && !_away)
        {
            var result = _engine.Tick(now);
            foreach (var id in result.Finished)
            {
                DisableFinishedReminder(id, now);
            }

            foreach (var reminder in result.Due)
            {
                Enqueue(reminder);
            }

            ShowNextPopup();
        }

        RefreshUi(now);
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e) => _ui.Post(_ =>
    {
        switch (e.Reason)
        {
            case SessionSwitchReason.SessionLock:
            case SessionSwitchReason.ConsoleDisconnect:
            case SessionSwitchReason.RemoteDisconnect:
                _away = true;
                break;

            case SessionSwitchReason.SessionUnlock:
            case SessionSwitchReason.ConsoleConnect:
            case SessionSwitchReason.RemoteConnect:
                if (_away)
                {
                    _away = false;
                    OnBackFromAway(DateTime.Now);
                }

                break;
        }
    }, null);

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            _ui.Post(_ => OnBackFromAway(DateTime.Now), null);
        }
    }

    /// <summary>Kullanıcı bilgisayardan uzaktaydı: zaten mola vermiş sayılır.</summary>
    private void OnBackFromAway(DateTime now)
    {
        if (_settings.ResetAfterAway)
        {
            _engine.ResetIntervals(now);
        }

        _lastTick = now;
        RefreshUi(now);
    }

    private void Enqueue(Reminder reminder)
    {
        if (_popupReminderId == reminder.Id || _queue.Any(r => r.Id == reminder.Id))
        {
            return;
        }

        _queue.Enqueue(reminder);
    }

    private void ShowNextPopup()
    {
        if (_popup is not null || _exiting || !_queue.TryDequeue(out var reminder))
        {
            return;
        }

        var popup = new ReminderPopup(reminder.Message, _settings.Display, _settings.SnoozeMinutes, _activeIcon);
        popup.SnoozeRequested += (_, _) => _engine.Snooze(reminder.Id, _settings.SnoozeDelay, DateTime.Now);
        popup.FormClosed += (_, _) =>
        {
            if (ReferenceEquals(_popup, popup))
            {
                _popup = null;
                _popupReminderId = null;
            }

            _sound.Stop();
            RefreshUi(DateTime.Now);
            _ui.Post(_ => ShowNextPopup(), null);
        };

        _popup = popup;
        _popupReminderId = reminder.Id;
        popup.Show();
        _sound.Play(_settings.Sound, _settings.CustomSoundPath);
    }

    private void DisableFinishedReminder(Guid id, DateTime now)
    {
        var reminder = _settings.Reminders.FirstOrDefault(r => r.Id == id);
        if (reminder is not { Enabled: true })
        {
            return;
        }

        reminder.Enabled = false;
        _store.Save(_settings);
        _engine.Update(_settings.Reminders, now);
        _settingsForm?.SetReminderEnabled(id, false);
    }

    private void TogglePause()
    {
        _paused = !_paused;
        var now = DateTime.Now;
        if (!_paused)
        {
            // Duraklatma bitince sayaçlar sıfırdan başlar; birikmiş hatırlatmalar art arda gelmez.
            _engine.ResetIntervals(now);
        }

        RefreshUi(now);
    }

    private void RefreshUi(DateTime now)
    {
        var upcoming = _engine.NextUpcoming();
        string status;
        string tooltipStatus;
        if (_paused)
        {
            status = tooltipStatus = "Duraklatıldı";
        }
        else if (upcoming is { } next)
        {
            string remaining = ReminderText.Remaining(next.Due - now);
            status = $"Sonraki: {remaining} · {ReminderText.Shorten(next.Reminder.Message, 40)}";
            tooltipStatus = $"Sonraki: {remaining}";
        }
        else
        {
            status = tooltipStatus = "Etkin hatırlatma yok";
        }

        _statusItem.Text = status;
        _pauseItem.Checked = _paused;

        Icon icon = _paused || upcoming is null ? _pausedIcon : _activeIcon;
        if (!ReferenceEquals(_trayIcon.Icon, icon))
        {
            _trayIcon.Icon = icon;
        }

        string tooltip = $"{AppName}\n{tooltipStatus}";
        if (tooltip.Length > MaxTooltipLength)
        {
            tooltip = tooltip[..MaxTooltipLength];
        }

        if (_trayIcon.Text != tooltip)
        {
            _trayIcon.Text = tooltip;
        }
    }

    private void ShowSettings()
    {
        if (_settingsForm is null || _settingsForm.IsDisposed)
        {
            var form = new SettingsForm(_settings, _sound, _activeIcon);
            form.Saved += (_, settings) => ApplySettings(settings);
            form.FormClosed += (_, _) =>
            {
                if (ReferenceEquals(_settingsForm, form))
                {
                    _settingsForm = null;
                }

                if (!_exiting)
                {
                    ShowHideHintOnce();
                }
            };
            _settingsForm = form;
            form.Show();
        }

        if (_settingsForm.WindowState == FormWindowState.Minimized)
        {
            _settingsForm.WindowState = FormWindowState.Normal;
        }

        _settingsForm.Activate();
    }

    private void ApplySettings(AppSettings settings)
    {
        var now = DateTime.Now;
        _settings = settings;
        _store.Save(_settings);
        _engine.Update(_settings.Reminders, now);
        RefreshUi(now);
    }

    private void ShowHideHintOnce()
    {
        // Bu ipucu yalnızca bir kez gösterilir; her seferinde çıkması rahatsız edici olur.
        if (File.Exists(HideHintMarkerPath))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(HideHintMarkerPath)!);
            File.WriteAllText(HideHintMarkerPath, string.Empty);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // İşaret dosyası yazılamazsa ipucu bir sonraki oturumda yeniden görünebilir; kritik değil.
        }

        _trayIcon.ShowBalloonTip(
            5000,
            AppName,
            "Uygulama arka planda çalışmaya devam ediyor. Ayarlara görev çubuğundaki gizli simgeler (^) bölümündeki göz simgesine sağ tıklayarak ulaşabilirsiniz.",
            ToolTipIcon.Info);
    }

    private void ToggleStartup()
    {
        if (!StartupManager.TrySetEnabled(!StartupManager.IsEnabled(), out string? error))
        {
            _trayIcon.ShowBalloonTip(5000, AppName, "Otomatik başlatma ayarı değiştirilemedi: " + error, ToolTipIcon.Error);
        }
    }

    protected override void ExitThreadCore()
    {
        _exiting = true;
        _timer.Stop();
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        _trayIcon.Visible = false;
        _queue.Clear();
        _popup?.Close();
        _settingsForm?.Close();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _showWait.Unregister(null);
            _showEvent.Dispose();
            _timer.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _menu.Dispose();
            _boldMenuFont.Dispose();
            _popup?.Dispose();
            _settingsForm?.Dispose();
            _sound.Dispose();
            _activeIcon.Dispose();
            _pausedIcon.Dispose();
            _ui.Dispose();
        }

        base.Dispose(disposing);
    }
}
