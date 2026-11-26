using MolaHatirlatici.Core;

namespace MolaHatirlatici;

/// <summary>Hatırlatma listesi, görünüm, ses, dil ve başlangıç ayarları.</summary>
internal sealed class SettingsForm : Form
{
    private readonly AppSettings _original;
    private readonly SoundService _sound;
    private readonly Icon _icon;
    private readonly TableLayoutPanel _root;
    private readonly FlowLayoutPanel _list;
    private readonly CheckBox _cornerCheck;
    private readonly CheckBox _centerCheck;
    private readonly NumericUpDown _snoozeBox;
    private readonly ComboBox _soundBox;
    private readonly TextBox _soundPathBox;
    private readonly ComboBox _languageBox;
    private readonly TrackBar _volumeBar;
    private readonly Label _volumeLabel;
    private readonly CheckBox _resetCheck;
    private readonly CheckBox _startupCheck;
    private readonly Font _headerFont;
    private readonly List<ReminderPopup> _previews = [];
    private int _lastSoundIndex;

    public event EventHandler<AppSettings>? Saved;

    public SettingsForm(AppSettings settings, SoundService sound, Icon icon)
    {
        _original = settings.Clone();
        _sound = sound;
        _icon = icon;

        AutoScaleMode = AutoScaleMode.None;
        Text = TrayApplicationContext.AppTitle + " - " + Lang.T("Ayarlar", "Settings");
        Icon = icon;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Padding = new Padding(Px(16));

        _headerFont = new Font(Font.FontFamily, 10f, FontStyle.Bold);

        // --- Hatırlatmalar ---
        _list = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BorderStyle = BorderStyle.FixedSingle,
            Size = new Size(Px(720), Px(176)),
            Padding = new Padding(Px(6)),
            Margin = new Padding(0, 0, 0, Px(6)),
        };
        foreach (var reminder in settings.Reminders)
        {
            AddRow(reminder);
        }

        var addButton = new Button { Text = Lang.T("+ Hatırlatma ekle", "+ Add reminder"), AutoSize = true, Margin = Padding.Empty };
        addButton.Click += (_, _) => AddNewRow();

        // --- Görünüm: ikisi birden seçilebilir ---
        _cornerCheck = new CheckBox { Text = Lang.T("Sağ altta bildirim olarak", "As a notification (bottom right)"), AutoSize = true, Checked = settings.ShowCorner };
        _centerCheck = new CheckBox { Text = Lang.T("Ekranın ortasında pencere olarak", "As a window (screen center)"), AutoSize = true, Checked = settings.ShowCenter };
        var previewButton = new Button { Text = Lang.T("Dene", "Try it"), AutoSize = true };
        previewButton.Click += (_, _) => ShowPreview();

        _snoozeBox = new NumericUpDown
        {
            Minimum = AppSettings.MinSnoozeMinutes,
            Maximum = AppSettings.MaxSnoozeMinutes,
            Value = settings.SnoozeMinutes,
            Width = Px(58),
            TextAlign = HorizontalAlignment.Right,
        };

        // --- Ses ---
        _soundBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Px(180) };
        _soundBox.Items.AddRange([
            Lang.T("Windows bildirim sesi", "Windows notification sound"),
            Lang.T("Özel ses dosyası", "Custom sound file"),
            Lang.T("Sessiz", "Silent"),
        ]);
        _soundPathBox = new TextBox
        {
            ReadOnly = true,
            Width = Px(300),
            Text = settings.CustomSoundPath ?? string.Empty,
            PlaceholderText = Lang.T("Ses dosyası seçilmedi", "No sound file selected"),
        };
        var browseButton = new Button { Text = Lang.T("Seç...", "Browse..."), AutoSize = true };
        browseButton.Click += (_, _) => BrowseSound();
        var listenButton = new Button { Text = Lang.T("Dinle", "Play"), AutoSize = true };
        _volumeBar = new TrackBar
        {
            Minimum = AppSettings.MinVolume,
            Maximum = AppSettings.MaxVolume,
            SmallChange = 5,
            LargeChange = 10,
            TickFrequency = 10,
            Value = Math.Clamp(settings.Volume, AppSettings.MinVolume, AppSettings.MaxVolume),
            Width = Px(220),
            AutoSize = false,
            Height = Px(32),
        };
        _volumeLabel = Caption(string.Empty);
        _volumeBar.ValueChanged += (_, _) => _volumeLabel.Text = $"%{_volumeBar.Value}";
        _volumeLabel.Text = $"%{_volumeBar.Value}";
        listenButton.Click += (_, _) => _sound.Play(SelectedSound, CurrentSoundPath, _volumeBar.Value);

        _soundBox.SelectedIndex = (int)settings.Sound;
        _lastSoundIndex = _soundBox.SelectedIndex;
        _soundBox.SelectedIndexChanged += (_, _) => OnSoundChanged();
        UpdateSoundControls();

        // --- Diğer ---
        _languageBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Px(140) };
        _languageBox.Items.AddRange(["Türkçe", "English"]);
        _languageBox.SelectedIndex = (int)Lang.Current;

        _resetCheck = new CheckBox
        {
            Text = Lang.T(
                "Uyku veya kilit ekranından dönünce \"her X dakikada bir\" sayaçlarını sıfırdan başlat",
                "Restart the \"every X minutes\" timers after sleep or the lock screen"),
            AutoSize = true,
            Checked = settings.ResetAfterAway,
        };
        _startupCheck = new CheckBox
        {
            Text = Lang.T(
                "Windows ile başlat (bilgisayar açılınca simge alanında hazır olsun)",
                "Start with Windows (ready in the notification area after startup)"),
            AutoSize = true,
            Checked = StartupManager.IsEnabled(),
        };

        var saveButton = new Button { Text = Lang.T("Kaydet", "Save"), AutoSize = true, MinimumSize = new Size(Px(90), 0) };
        var cancelButton = new Button { Text = Lang.T("İptal", "Cancel"), AutoSize = true, MinimumSize = new Size(Px(90), 0) };
        saveButton.Click += (_, _) => Save();
        cancelButton.Click += (_, _) => Close();

        _root = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 1,
            Location = new Point(Padding.Left, Padding.Top),
            Margin = Padding.Empty,
        };
        _root.Controls.Add(Header(Lang.T("Hatırlatmalar", "Reminders"), first: true));
        _root.Controls.Add(_list);
        _root.Controls.Add(addButton);
        _root.Controls.Add(Header(Lang.T("Görünüm", "Appearance")));
        _root.Controls.Add(Row(_cornerCheck, _centerCheck, previewButton));
        _root.Controls.Add(Row(
            Caption(Lang.T("\"Ertele\" düğmesi hatırlatmayı", "\"Snooze\" shows the reminder again after")),
            _snoozeBox,
            Caption(Lang.T("dakika sonraya ertelesin", "minutes"))));
        _root.Controls.Add(Header(Lang.T("Ses", "Sound")));
        _root.Controls.Add(Row(_soundBox, _soundPathBox, browseButton, listenButton));
        _root.Controls.Add(Row(Caption(Lang.T("Ses seviyesi:", "Volume:")), _volumeBar, _volumeLabel));
        _root.Controls.Add(Header(Lang.T("Diğer", "Other")));
        _root.Controls.Add(Row(Caption("Dil / Language:"), _languageBox));
        _root.Controls.Add(_resetCheck);
        _root.Controls.Add(_startupCheck);

        var buttons = Row(cancelButton, saveButton);
        buttons.FlowDirection = FlowDirection.RightToLeft;
        buttons.Anchor = AnchorStyles.Right;
        buttons.Margin = new Padding(0, Px(16), 0, 0);
        _root.Controls.Add(buttons);
        Controls.Add(_root);

        AcceptButton = saveButton;
        CancelButton = cancelButton;
    }

    /// <summary>Tek seferlik hatırlatma gösterildikten sonra uygulama onu kapatır; açık penceredeki satır da güncellensin.</summary>
    public void SetReminderEnabled(Guid id, bool enabled)
    {
        foreach (var row in _list.Controls.OfType<ReminderRow>())
        {
            if (row.Id == id)
            {
                row.SetEnabled(enabled);
            }
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var preferred = _root.GetPreferredSize(Size.Empty);
        ClientSize = new Size(preferred.Width + Padding.Horizontal, preferred.Height + Padding.Vertical);
        CenterToScreen();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        ClosePreviews();
        base.OnFormClosed(e);
    }

    private SoundMode SelectedSound => (SoundMode)Math.Max(0, _soundBox.SelectedIndex);

    private string? CurrentSoundPath => _soundPathBox.Text.Length == 0 ? null : _soundPathBox.Text;

    private void AddRow(Reminder reminder)
    {
        var row = new ReminderRow(reminder);
        row.DeleteRequested += (_, _) =>
        {
            _list.Controls.Remove(row);
            row.Dispose();
        };
        _list.Controls.Add(row);
    }

    private void AddNewRow()
    {
        var reminder = new Reminder { Kind = ReminderKind.Interval, IntervalMinutes = 60, Message = string.Empty };
        AddRow(reminder);
        var row = (ReminderRow)_list.Controls[^1];
        _list.ScrollControlIntoView(row);
        row.FocusMessage();
    }

    private void OnSoundChanged()
    {
        if (SelectedSound == SoundMode.Custom && CurrentSoundPath is null && !BrowseSound())
        {
            // Dosya seçmekten vazgeçildi: önceki seçime dön.
            _soundBox.SelectedIndex = _lastSoundIndex;
            return;
        }

        _lastSoundIndex = _soundBox.SelectedIndex;
        UpdateSoundControls();
    }

    private bool BrowseSound()
    {
        using var dialog = new OpenFileDialog
        {
            Title = Lang.T("Hatırlatma sesi seçin", "Choose a reminder sound"),
            Filter = SoundService.FileFilter,
            CheckFileExists = true,
        };
        if (CurrentSoundPath is { } current && File.Exists(current))
        {
            dialog.InitialDirectory = Path.GetDirectoryName(current);
        }

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return false;
        }

        _soundPathBox.Text = dialog.FileName;
        if (SelectedSound != SoundMode.Custom)
        {
            _soundBox.SelectedIndex = (int)SoundMode.Custom;
        }

        _sound.Play(SoundMode.Custom, dialog.FileName, _volumeBar.Value);
        return true;
    }

    private void UpdateSoundControls() => _soundPathBox.Enabled = SelectedSound == SoundMode.Custom;

    private void ShowPreview()
    {
        ClosePreviews();
        if (!_cornerCheck.Checked && !_centerCheck.Checked)
        {
            ShowNoDisplayWarning();
            return;
        }

        string message = _list.Controls.OfType<ReminderRow>()
            .Select(r => r.ToReminder())
            .FirstOrDefault(r => r.Enabled && r.Message.Length > 0)?.Message
            ?? Lang.T("Bu bir deneme hatırlatmasıdır", "This is a test reminder");

        foreach (var mode in SelectedModes())
        {
            var preview = new ReminderPopup(message, mode, (int)_snoozeBox.Value, _icon);
            preview.FormClosed += (_, _) =>
            {
                _previews.Remove(preview);
                if (preview.Result != PopupResult.None)
                {
                    // Gerçek hatırlatmadaki gibi: birinde düğmeye basılınca hepsi kapanır.
                    ClosePreviews();
                }

                if (_previews.Count == 0)
                {
                    _sound.Stop();
                }
            };
            _previews.Add(preview);
            preview.Show();
        }

        _sound.Play(SelectedSound, CurrentSoundPath, _volumeBar.Value);
    }

    private IEnumerable<DisplayMode> SelectedModes()
    {
        if (_cornerCheck.Checked)
        {
            yield return DisplayMode.Corner;
        }

        if (_centerCheck.Checked)
        {
            yield return DisplayMode.Center;
        }
    }

    private void ClosePreviews()
    {
        foreach (var preview in _previews.ToList())
        {
            preview.Close();
        }
    }

    private void ShowNoDisplayWarning() =>
        MessageBox.Show(
            this,
            Lang.T(
                "Hatırlatmanın görünmesi için \"Görünüm\" bölümünden en az bir seçeneği işaretleyin.",
                "Tick at least one option under \"Appearance\" so the reminder can be shown."),
            Text,
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);

    private void Save()
    {
        var now = DateTime.Now;
        var rows = _list.Controls.OfType<ReminderRow>().ToList();
        foreach (var row in rows)
        {
            if (row.Validate(now) is { } error)
            {
                _list.ScrollControlIntoView(row);
                MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        if (!_cornerCheck.Checked && !_centerCheck.Checked)
        {
            ShowNoDisplayWarning();
            return;
        }

        var settings = _original.Clone();
        settings.Reminders = rows.Select(r => r.ToReminder()).ToList();
        settings.ShowCorner = _cornerCheck.Checked;
        settings.ShowCenter = _centerCheck.Checked;
        settings.SnoozeMinutes = (int)_snoozeBox.Value;
        settings.Sound = SelectedSound;
        settings.CustomSoundPath = CurrentSoundPath;
        settings.Volume = _volumeBar.Value;
        settings.ResetAfterAway = _resetCheck.Checked;
        settings.Language = (AppLanguage)_languageBox.SelectedIndex;
        settings.Normalize();

        if (_startupCheck.Checked != StartupManager.IsEnabled()
            && !StartupManager.TrySetEnabled(_startupCheck.Checked, out string? startupError))
        {
            MessageBox.Show(
                this,
                Lang.T("Otomatik başlatma ayarı değiştirilemedi: ", "Could not change the startup setting: ") + startupError,
                Text,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        Saved?.Invoke(this, settings);
        Close();
    }

    private Label Header(string text, bool first = false) => new()
    {
        Text = text,
        AutoSize = true,
        Font = _headerFont,
        Margin = new Padding(0, first ? 0 : Px(16), 0, Px(6)),
    };

    private Label Caption(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Margin = new Padding(0, Px(6), Px(4), 0),
    };

    private FlowLayoutPanel Row(params Control[] controls)
    {
        var panel = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 0, 0, Px(4)),
        };
        foreach (var control in controls)
        {
            if (control is not Label)
            {
                control.Margin = new Padding(0, Px(2), Px(8), 0);
            }

            panel.Controls.Add(control);
        }

        return panel;
    }

    private int Px(int logical) => LogicalToDeviceUnits(logical);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _headerFont.Dispose();
        }
    }
}
