using Microsoft.Win32;
using MolaHatirlatici.Core;

namespace MolaHatirlatici;

/// <summary>
/// Bildirim alanındaki göz simgesini, sağ tık menüsünü ve her saniye çalışan
/// hatırlatma döngüsünü yönetir.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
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
    private readonly ToolStripMenuItem _statusItem = new() { Enabled = false };
    private readonly ToolStripMenuItem _pauseItem = new();
    private readonly ToolStripMenuItem _startupItem = new();
    private readonly System.Windows.Forms.Timer _timer;
    private readonly EventWaitHandle _showEvent;
    private readonly RegisteredWaitHandle _showWait;

    private readonly Queue<Reminder> _queue = new();

    /// <summary>Şu an ekranda olan hatırlatmanın kartları (sağ alt ve/veya orta).</summary>
    private readonly List<ReminderPopup> _popups = [];
    private Guid? _popupReminderId;
    private SettingsForm? _settingsForm;
    private DateTime _lastTick;
    private bool _paused;
    private bool _away;
    private bool _exiting;

    /// <summary>Uygulamanın o anki dildeki adı.</summary>
    internal static string AppTitle => Lang.T("Mola Hatırlatıcı", "Break Reminder");

    public TrayApplicationContext(bool startHidden)
    {
        _ui = new WindowsFormsSynchronizationContext();

        var saved = _store.Load();
        bool isFirstRun = saved is null;
        Lang.Current = saved?.Language ?? Lang.Detect();
        _settings = saved ?? AppSettings.CreateDefault();
        _settings.Language = Lang.Current;
        _settings.TranslateDefaultMessages(Lang.Current);
        if (isFirstRun)
        {
            _store.Save(_settings);
        }

        var now = DateTime.Now;
        _engine = new ReminderEngine(_settings.Reminders, now);
        _lastTick = now;

        _menu = new ContextMenuStrip();
        _boldMenuFont = new Font(_menu.Font, FontStyle.Bold);
        _pauseItem.Click += (_, _) => TogglePause();
        _startupItem.Click += (_, _) => ToggleStartup();
        BuildMenu();
        _menu.Opening += (_, _) =>
        {
            _startupItem.Checked = StartupManager.IsEnabled();
            RefreshUi(DateTime.Now);
        };

        _trayIcon = new NotifyIcon
        {
            Icon = _activeIcon,
            Text = AppTitle,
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

    /// <summary>Menüyü o anki dilde (yeniden) kurar.</summary>
    private void BuildMenu()
    {
        _pauseItem.Text = Lang.T("Hatırlatmaları duraklat", "Pause reminders");
        _startupItem.Text = Lang.T("Windows ile başlat", "Start with Windows");

        var languageItem = new ToolStripMenuItem("Dil / Language");
        foreach (var (language, name) in new[] { (AppLanguage.Turkish, "Türkçe"), (AppLanguage.English, "English") })
        {
            languageItem.DropDownItems.Add(new ToolStripMenuItem(name, null, (_, _) => ChangeLanguage(language))
            {
                Checked = Lang.Current == language,
            });
        }

        var oldItems = _menu.Items.Cast<ToolStripItem>()
            .Where(i => i != _statusItem && i != _pauseItem && i != _startupItem)
            .ToList();
        _menu.Items.Clear();
        foreach (var item in oldItems)
        {
            item.Dispose();
        }

        _menu.Items.AddRange(new ToolStripItem[]
        {
            _statusItem,
            new ToolStripSeparator(),
            new ToolStripMenuItem(Lang.T("Ayarlar...", "Settings..."), null, (_, _) => ShowSettings()) { Font = _boldMenuFont },
            _pauseItem,
            new ToolStripSeparator(),
            languageItem,
            _startupItem,
            new ToolStripMenuItem(Lang.T("Çıkış", "Exit"), null, (_, _) => ExitThread()),
        });
    }

    private void ChangeLanguage(AppLanguage language)
    {
        if (Lang.Current == language)
        {
            return;
        }

        var settings = _settings.Clone();
        settings.Language = language;
        settings.TranslateDefaultMessages(language);
        ApplySettings(settings, reopenSettings: true);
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

            ShowNextReminder();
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

    /// <summary>Sıradaki hatırlatmayı seçili biçimlerde (sağ alt, orta ya da ikisi) gösterir.</summary>
    private void ShowNextReminder()
    {
        if (_popups.Count > 0 || _exiting || !_queue.TryDequeue(out var reminder))
        {
            return;
        }

        var modes = new List<DisplayMode>();
        if (_settings.ShowCorner)
        {
            modes.Add(DisplayMode.Corner);
        }

        if (_settings.ShowCenter)
        {
            modes.Add(DisplayMode.Center);
        }

        _popupReminderId = reminder.Id;
        foreach (var mode in modes)
        {
            var popup = new ReminderPopup(reminder.Message, mode, _settings.SnoozeMinutes, _activeIcon);
            popup.SnoozeRequested += (_, _) => _engine.Snooze(reminder.Id, _settings.SnoozeDelay, DateTime.Now);
            popup.FormClosed += (_, _) => OnPopupClosed(popup, reminder.Id);
            _popups.Add(popup);
            popup.Show();
        }

        _sound.Play(_settings.Sound, _settings.CustomSoundPath, _settings.Volume);
    }

    private void OnPopupClosed(ReminderPopup popup, Guid reminderId)
    {
        _popups.Remove(popup);

        if (popup.Result == PopupResult.TurnedOff)
        {
            TurnOffReminder(reminderId);
        }

        // Kartlardan birinde "Atla" ya da "Ertele"ye basıldıysa diğeri de kapansın.
        // Sağ alttaki kart yalnızca süresi dolduğu için kapandıysa ortadaki açık kalır.
        if (popup.Result != PopupResult.None)
        {
            foreach (var other in _popups.ToList())
            {
                other.Close();
            }
        }

        if (_popups.Count > 0)
        {
            return;
        }

        _popupReminderId = null;
        _sound.Stop();
        RefreshUi(DateTime.Now);
        _ui.Post(_ => ShowNextReminder(), null);
    }

    /// <summary>"Bir daha gösterme": hatırlatma ayarlarda kapatılır, bekleyen ertelemesi de iptal olur.</summary>
    private void TurnOffReminder(Guid id)
    {
        var reminder = _settings.Reminders.FirstOrDefault(r => r.Id == id);
        if (reminder is null)
        {
            return;
        }

        var now = DateTime.Now;
        reminder.Enabled = false;
        _store.Save(_settings);
        _engine.Update(_settings.Reminders, now);
        _settingsForm?.SetReminderEnabled(id, false);
        RefreshUi(now);

        _trayIcon.ShowBalloonTip(
            4000,
            AppTitle,
            Lang.T(
                $"\"{ReminderText.Shorten(reminder.Message, 60)}\" kapatıldı. Ayarlar'dan yeniden açabilirsiniz.",
                $"\"{ReminderText.Shorten(reminder.Message, 60)}\" was turned off. You can turn it back on in Settings."),
            ToolTipIcon.Info);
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
            status = tooltipStatus = Lang.T("Duraklatıldı", "Paused");
        }
        else if (upcoming is { } next)
        {
            string remaining = ReminderText.Remaining(next.Due - now);
            string label = Lang.T("Sonraki", "Next");
            status = $"{label}: {remaining} · {ReminderText.Shorten(next.Reminder.Message, 40)}";
            tooltipStatus = $"{label}: {remaining}";
        }
        else
        {
            status = tooltipStatus = Lang.T("Etkin hatırlatma yok", "No active reminders");
        }

        _statusItem.Text = status;
        _pauseItem.Checked = _paused;

        Icon icon = _paused || upcoming is null ? _pausedIcon : _activeIcon;
        if (!ReferenceEquals(_trayIcon.Icon, icon))
        {
            _trayIcon.Icon = icon;
        }

        string tooltip = $"{AppTitle}\n{tooltipStatus}";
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
            form.Saved += (_, settings) => ApplySettings(settings, reopenSettings: false);
            form.FormClosed += (_, _) =>
            {
                if (ReferenceEquals(_settingsForm, form))
                {
                    _settingsForm = null;
                    if (!_exiting)
                    {
                        ShowHideHintOnce();
                    }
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

    /// <param name="reopenSettings">Dil tepsi menüsünden değiştiyse açık ayarlar penceresi yeni dilde yeniden açılır.</param>
    private void ApplySettings(AppSettings settings, bool reopenSettings)
    {
        var now = DateTime.Now;
        bool languageChanged = settings.Language is { } language && language != Lang.Current;
        if (languageChanged)
        {
            Lang.Current = settings.Language!.Value;
            settings.TranslateDefaultMessages(Lang.Current);
        }

        _settings = settings;
        _store.Save(_settings);
        _engine.Update(_settings.Reminders, now);

        if (languageChanged)
        {
            BuildMenu();

            // Açık ayarlar penceresi eski dilde kalmasın: kapatıp yeni dilde yeniden aç.
            if (reopenSettings && _settingsForm is { IsDisposed: false } open)
            {
                _settingsForm = null;
                open.Close();
                ShowSettings();
            }
        }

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
            AppTitle,
            Lang.T(
                "Uygulama arka planda çalışmaya devam ediyor. Ayarlara görev çubuğundaki gizli simgeler (^) bölümündeki göz simgesine sağ tıklayarak ulaşabilirsiniz.",
                "The app keeps running in the background. Right-click the eye icon under hidden icons (^) on the taskbar to open the settings."),
            ToolTipIcon.Info);
    }

    private void ToggleStartup()
    {
        if (!StartupManager.TrySetEnabled(!StartupManager.IsEnabled(), out string? error))
        {
            _trayIcon.ShowBalloonTip(
                5000,
                AppTitle,
                Lang.T("Otomatik başlatma ayarı değiştirilemedi: ", "Could not change the startup setting: ") + error,
                ToolTipIcon.Error);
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
        foreach (var popup in _popups.ToList())
        {
            popup.Close();
        }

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
            _statusItem.Dispose();
            _pauseItem.Dispose();
            _startupItem.Dispose();
            _boldMenuFont.Dispose();
            _settingsForm?.Dispose();
            _sound.Dispose();
            _activeIcon.Dispose();
            _pausedIcon.Dispose();
            _ui.Dispose();
        }

        base.Dispose(disposing);
    }
}
