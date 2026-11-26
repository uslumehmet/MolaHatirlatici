using MolaHatirlatici.Core;

namespace MolaHatirlatici;

/// <summary>
/// Ayarlar penceresindeki tek bir hatırlatma satırı:
/// [✓] [Aralıklı ▾]  Her [20] dakikada bir   [20 saniye uzağa bakınız]  [Sil]
/// [✓] [Her gün ▾]   saat [15:00]            [Kalkın, biraz esneyin]   [Sil]
/// </summary>
internal sealed class ReminderRow : FlowLayoutPanel
{

    private readonly Guid _id;
    private readonly CheckBox _enabledCheck;
    private readonly ComboBox _kindBox;
    private readonly FlowLayoutPanel _schedulePanel;
    private readonly Label _prefixLabel;
    private readonly Label _suffixLabel;
    private readonly NumericUpDown _minutesBox;
    private readonly DateTimePicker _dailyPicker;
    private readonly DateTimePicker _oncePicker;
    private readonly TextBox _messageBox;
    private bool _loaded;

    public event EventHandler? DeleteRequested;

    public ReminderRow(Reminder reminder)
    {
        _id = reminder.Id;

        AutoSize = true;
        WrapContents = false;
        FlowDirection = FlowDirection.LeftToRight;
        Margin = new Padding(0, 0, 0, Px(4));

        _enabledCheck = new CheckBox
        {
            AutoSize = true,
            Checked = reminder.Enabled,
            Margin = new Padding(0, Px(6), Px(4), 0),
        };

        _kindBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = Px(90),
            Margin = new Padding(0, Px(2), Px(8), 0),
        };
        _kindBox.Items.AddRange([Lang.T("Aralıklı", "Repeating"), Lang.T("Her gün", "Daily"), Lang.T("Bir kez", "Once")]);

        _prefixLabel = CreateLabel();
        _suffixLabel = CreateLabel();

        _minutesBox = new NumericUpDown
        {
            Minimum = Reminder.MinIntervalMinutes,
            Maximum = Reminder.MaxIntervalMinutes,
            Value = Math.Clamp(reminder.IntervalMinutes, Reminder.MinIntervalMinutes, Reminder.MaxIntervalMinutes),
            Width = Px(58),
            TextAlign = HorizontalAlignment.Right,
            Margin = new Padding(Px(2), Px(2), Px(2), 0),
        };

        _dailyPicker = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Value = DateTime.Today + reminder.DailyTime.ToTimeSpan(),
            Width = Px(66),
            Margin = new Padding(Px(2), Px(2), Px(2), 0),
        };

        _oncePicker = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = Lang.IsEnglish ? "yyyy-MM-dd HH:mm" : "dd.MM.yyyy HH:mm",
            Value = ClampToPicker(reminder.OnceAt),
            Width = Px(135),
            Margin = new Padding(0, Px(2), Px(2), 0),
        };

        // Hangi türde olursa olsun mesaj kutuları alt alta hizalı dursun diye zamanlama alanı sabit genişlikte.
        _schedulePanel = new FlowLayoutPanel
        {
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Size = new Size(Px(215), Px(30)),
            Margin = new Padding(0, 0, Px(8), 0),
        };

        _messageBox = new TextBox
        {
            Text = reminder.Message,
            MaxLength = Reminder.MaxMessageLength,
            Width = Px(240),
            Margin = new Padding(0, Px(3), Px(8), 0),
            PlaceholderText = Lang.T("Gösterilecek mesaj", "Message to show"),
        };

        var deleteButton = new Button
        {
            Text = Lang.T("Sil", "Delete"),
            AutoSize = true,
            Margin = new Padding(0, Px(1), 0, 0),
        };
        deleteButton.Click += (_, _) => DeleteRequested?.Invoke(this, EventArgs.Empty);

        Controls.AddRange(new Control[] { _enabledCheck, _kindBox, _schedulePanel, _messageBox, deleteButton });

        _kindBox.SelectedIndexChanged += (_, _) => LayoutSchedule();
        _kindBox.SelectedIndex = (int)reminder.Kind;
        _loaded = true;
    }

    public Guid Id => _id;

    public void SetEnabled(bool enabled) => _enabledCheck.Checked = enabled;

    public void FocusMessage()
    {
        _messageBox.Focus();
        _messageBox.SelectAll();
    }

    public Reminder ToReminder() => new()
    {
        Id = _id,
        Enabled = _enabledCheck.Checked,
        Kind = SelectedKind,
        IntervalMinutes = (int)_minutesBox.Value,
        DailyTime = new TimeOnly(_dailyPicker.Value.Hour, _dailyPicker.Value.Minute),
        OnceAt = AppSettings.TrimSeconds(_oncePicker.Value),
        Message = _messageBox.Text.Trim(),
    };

    /// <summary>Kaydetmeden önce kontrol; sorun varsa kullanıcıya gösterilecek açıklamayı döner.</summary>
    public string? Validate(DateTime now)
    {
        if (_messageBox.Text.Trim().Length == 0)
        {
            _messageBox.Focus();
            return Lang.T("Mesaj boş bırakılamaz.", "The message cannot be empty.");
        }

        if (_enabledCheck.Checked && SelectedKind == ReminderKind.Once && AppSettings.TrimSeconds(_oncePicker.Value) <= now)
        {
            _oncePicker.Focus();
            return Lang.T(
                "\"Bir kez\" hatırlatmasının zamanı geçmiş. İleri bir tarih seçin ya da işaretini kaldırın.",
                "The time of a \"Once\" reminder has already passed. Pick a later time or untick it.");
        }

        return null;
    }

    private ReminderKind SelectedKind => _kindBox.SelectedIndex < 0 ? ReminderKind.Interval : (ReminderKind)_kindBox.SelectedIndex;

    private void LayoutSchedule()
    {
        _schedulePanel.SuspendLayout();
        _schedulePanel.Controls.Clear();
        switch (SelectedKind)
        {
            case ReminderKind.Interval:
                _prefixLabel.Text = Lang.T("Her", "Every");
                _suffixLabel.Text = Lang.T("dakikada bir", "minutes");
                _schedulePanel.Controls.AddRange(new Control[] { _prefixLabel, _minutesBox, _suffixLabel });
                break;

            case ReminderKind.Daily:
                _prefixLabel.Text = Lang.T("saat", "at");
                _schedulePanel.Controls.AddRange(new Control[] { _prefixLabel, _dailyPicker });
                break;

            default:
                // Kullanıcı türü "Bir kez"e çevirdiğinde geçmiş bir tarih yerine yarın sabahı öner.
                if (_loaded && _oncePicker.Value <= DateTime.Now)
                {
                    _oncePicker.Value = DateTime.Today.AddDays(1).AddHours(10);
                }

                if (Lang.IsEnglish)
                {
                    _prefixLabel.Text = "on";
                    _schedulePanel.Controls.AddRange(new Control[] { _prefixLabel, _oncePicker });
                }
                else
                {
                    _suffixLabel.Text = "zamanında";
                    _schedulePanel.Controls.AddRange(new Control[] { _oncePicker, _suffixLabel });
                }

                break;
        }

        _schedulePanel.ResumeLayout();
    }

    private Label CreateLabel() => new()
    {
        AutoSize = true,
        Margin = new Padding(0, Px(6), 0, 0),
    };

    private static DateTime ClampToPicker(DateTime value) =>
        value < DateTimePicker.MinimumDateTime || value > DateTimePicker.MaximumDateTime
            ? DateTime.Today.AddDays(1).AddHours(10)
            : value;

    private int Px(int logical) => LogicalToDeviceUnits(logical);
}
