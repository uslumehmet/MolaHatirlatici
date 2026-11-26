using MolaHatirlatici.Core;

namespace MolaHatirlatici;

/// <summary>Hatırlatma listesi, görünüm, ses ve başlangıç ayarları.</summary>
internal sealed class SettingsForm : Form
{
    private static readonly string[] SoundNames = ["Windows bildirim sesi", "Özel ses dosyası", "Sessiz"];

    private readonly AppSettings _original;
    private readonly SoundService _sound;
    private readonly Icon _icon;
    private readonly TableLayoutPanel _root;
    private readonly FlowLayoutPanel _list;
    private readonly RadioButton _cornerRadio;
    private readonly RadioButton _centerRadio;
    private readonly NumericUpDown _snoozeBox;
    private readonly ComboBox _soundBox;
    private readonly TextBox _soundPathBox;
    private readonly Button _browseButton;
    private readonly CheckBox _resetCheck;
    private readonly CheckBox _startupCheck;
    private readonly Font _headerFont;
    private ReminderPopup? _preview;
    private int _lastSoundIndex;

    public event EventHandler<AppSettings>? Saved;

    public SettingsForm(AppSettings settings, SoundService sound, Icon icon)
    {
        _original = settings.Clone();
        _sound = sound;
        _icon = icon;

        AutoScaleMode = AutoScaleMode.None;
        Text = TrayApplicationContext.AppName + " - Ayarlar";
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

        var addButton = new Button { Text = "+ Hatırlatma ekle", AutoSize = true, Margin = Padding.Empty };
        addButton.Click += (_, _) => AddNewRow();

        // --- Bildirim ---
        _cornerRadio = new RadioButton { Text = "Sağ altta bildirim olarak", AutoSize = true, Checked = settings.Display == DisplayMode.Corner };
        _centerRadio = new RadioButton { Text = "Ekranın ortasında pencere olarak", AutoSize = true, Checked = settings.Display == DisplayMode.Center };
        var previewButton = new Button { Text = "Dene", AutoSize = true };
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
        _soundBox.Items.AddRange(SoundNames);
        _soundPathBox = new TextBox
        {
            ReadOnly = true,
            Width = Px(300),
            Text = settings.CustomSoundPath ?? string.Empty,
            PlaceholderText = "Ses dosyası seçilmedi",
        };
        _browseButton = new Button { Text = "Seç...", AutoSize = true };
        _browseButton.Click += (_, _) => BrowseSound();
        var listenButton = new Button { Text = "Dinle", AutoSize = true };
        listenButton.Click += (_, _) => _sound.Play(SelectedSound, CurrentSoundPath);

        _soundBox.SelectedIndex = (int)settings.Sound;
        _lastSoundIndex = _soundBox.SelectedIndex;
        _soundBox.SelectedIndexChanged += (_, _) => OnSoundChanged();
        UpdateSoundControls();

        // --- Diğer ---
        _resetCheck = new CheckBox
        {
            Text = "Uyku veya kilit ekranından dönünce \"her X dakikada bir\" sayaçlarını sıfırdan başlat",
            AutoSize = true,
            Checked = settings.ResetAfterAway,
        };
        _startupCheck = new CheckBox
        {
            Text = "Windows ile başlat (bilgisayar açılınca simge alanında hazır olsun)",
            AutoSize = true,
            Checked = StartupManager.IsEnabled(),
        };

        var saveButton = new Button { Text = "Kaydet", AutoSize = true, MinimumSize = new Size(Px(90), 0) };
        var cancelButton = new Button { Text = "İptal", AutoSize = true, MinimumSize = new Size(Px(90), 0) };
        saveButton.Click += (_, _) => Save();
        cancelButton.Click += (_, _) => Close();

        _root = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 1,
            Location = new Point(Padding.Left, Padding.Top),
            Margin = Padding.Empty,
        };
        _root.Controls.Add(Header("Hatırlatmalar", first: true));
        _root.Controls.Add(_list);
        _root.Controls.Add(addButton);
        _root.Controls.Add(Header("Görünüm"));
        _root.Controls.Add(Row(_cornerRadio, _centerRadio, previewButton));
        _root.Controls.Add(Row(Caption("\"Ertele\" düğmesi hatırlatmayı"), _snoozeBox, Caption("dakika sonraya ertelesin")));
        _root.Controls.Add(Header("Ses"));
        _root.Controls.Add(Row(_soundBox, _soundPathBox, _browseButton, listenButton));
        _root.Controls.Add(Header("Diğer"));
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
        _preview?.Close();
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
            Title = "Hatırlatma sesi seçin",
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

        _sound.Play(SoundMode.Custom, dialog.FileName);
        return true;
    }

    private void UpdateSoundControls()
    {
        bool custom = SelectedSound == SoundMode.Custom;
        _soundPathBox.Enabled = custom;
    }

    private void ShowPreview()
    {
        _preview?.Close();

        string message = _list.Controls.OfType<ReminderRow>()
            .Select(r => r.ToReminder())
            .FirstOrDefault(r => r.Enabled && r.Message.Length > 0)?.Message
            ?? "Bu bir deneme hatırlatmasıdır";

        var preview = new ReminderPopup(
            message,
            _centerRadio.Checked ? DisplayMode.Center : DisplayMode.Corner,
            (int)_snoozeBox.Value,
            _icon);
        preview.FormClosed += (_, _) =>
        {
            if (ReferenceEquals(_preview, preview))
            {
                _preview = null;
            }

            _sound.Stop();
        };
        _preview = preview;
        preview.Show();
        _sound.Play(SelectedSound, CurrentSoundPath);
    }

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

        var settings = _original.Clone();
        settings.Reminders = rows.Select(r => r.ToReminder()).ToList();
        settings.Display = _centerRadio.Checked ? DisplayMode.Center : DisplayMode.Corner;
        settings.SnoozeMinutes = (int)_snoozeBox.Value;
        settings.Sound = SelectedSound;
        settings.CustomSoundPath = CurrentSoundPath;
        settings.ResetAfterAway = _resetCheck.Checked;
        settings.Normalize();

        if (_startupCheck.Checked != StartupManager.IsEnabled()
            && !StartupManager.TrySetEnabled(_startupCheck.Checked, out string? startupError))
        {
            MessageBox.Show(this, "Otomatik başlatma ayarı değiştirilemedi: " + startupError, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
