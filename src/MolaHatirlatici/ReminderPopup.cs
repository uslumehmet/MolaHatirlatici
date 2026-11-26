using Microsoft.Win32;
using MolaHatirlatici.Core;

namespace MolaHatirlatici;

/// <summary>Kartın nasıl kapandığı.</summary>
internal enum PopupResult
{
    /// <summary>Kullanıcı bir şey yapmadı (sağ alttaki kart süresi dolunca kapandı ya da uygulama kapattı).</summary>
    None,
    Skipped,
    Snoozed,

    /// <summary>"Bir daha gösterme": hatırlatma kapatılsın.</summary>
    TurnedOff,
}

/// <summary>
/// Hatırlatma kartı. Sağ altta bildirim gibi ya da ekranın ortasında pencere olarak açılır.
/// Odağı çalmaz: o sırada yazı yazan kullanıcının tuşları pencereye kaçmaz.
/// </summary>
internal sealed class ReminderPopup : Form
{
    /// <summary>Sağ alttaki bildirim, üzerine gelinmezse bu süre sonra kendiliğinden kapanır.</summary>
    private static readonly TimeSpan CornerLifetime = TimeSpan.FromSeconds(15);

    private const int WsExTopmost = 0x00000008;
    private const int WsExToolWindow = 0x00000080;
    private const int CsDropShadow = 0x00020000;

    private readonly DisplayMode _mode;
    private readonly TableLayoutPanel _root;
    private readonly Font _titleFont;
    private readonly Font _messageFont;
    private readonly Bitmap _eye;
    private readonly Color _border;
    private readonly System.Windows.Forms.Timer? _lifetimeTimer;
    private TimeSpan _remaining = CornerLifetime;

    public event EventHandler? SnoozeRequested;

    public PopupResult Result { get; private set; }

    public ReminderPopup(string message, DisplayMode mode, int snoozeMinutes, Icon icon)
    {
        _mode = mode;
        bool center = mode == DisplayMode.Center;
        bool dark = IsDarkTheme();

        var back = dark ? Color.FromArgb(43, 43, 43) : Color.White;
        var fore = dark ? Color.FromArgb(243, 243, 243) : Color.FromArgb(26, 26, 26);
        var muted = dark ? Color.FromArgb(170, 170, 170) : Color.FromArgb(96, 96, 96);
        _border = dark ? Color.FromArgb(70, 70, 70) : Color.FromArgb(210, 210, 210);

        AutoScaleMode = AutoScaleMode.None;
        Text = TrayApplicationContext.AppTitle;
        Icon = icon;
        BackColor = back;
        ForeColor = fore;
        TopMost = true;
        ShowInTaskbar = center;
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = center ? FormBorderStyle.FixedDialog : FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        Padding = new Padding(Px(center ? 24 : 16));

        _titleFont = new Font(Font.FontFamily, 9f, FontStyle.Regular);
        _messageFont = new Font(Font.FontFamily, center ? 15f : 11.5f, FontStyle.Bold);
        _eye = IconFactory.CreateEyeBitmap(IconFactory.ActiveColor, Px(center ? 48 : 32));

        var picture = new PictureBox
        {
            Image = _eye,
            SizeMode = PictureBoxSizeMode.AutoSize,
            Margin = new Padding(0, Px(2), Px(center ? 16 : 12), 0),
        };
        var title = new Label
        {
            Text = TrayApplicationContext.AppTitle,
            AutoSize = true,
            Font = _titleFont,
            ForeColor = muted,
            Margin = new Padding(0, 0, 0, Px(4)),
        };
        var messageLabel = new Label
        {
            Text = message,
            AutoSize = true,
            Font = _messageFont,
            MaximumSize = new Size(Px(center ? 440 : 280), 0),
            UseMnemonic = false,
            Margin = Padding.Empty,
        };

        var skipButton = CreateButton(Lang.T("Atla", "Skip"), back, fore, _border);
        var snoozeButton = CreateButton(Lang.T($"{snoozeMinutes} dk ertele", $"Snooze {snoozeMinutes} min"), back, fore, _border);
        skipButton.Click += (_, _) =>
        {
            Result = PopupResult.Skipped;
            Close();
        };
        snoozeButton.Click += (_, _) =>
        {
            Result = PopupResult.Snoozed;
            SnoozeRequested?.Invoke(this, EventArgs.Empty);
            Close();
        };
        var turnOffButton = CreateButton(Lang.T("Bir daha gösterme", "Don't show again"), back, fore, _border);
        turnOffButton.Click += (_, _) =>
        {
            Result = PopupResult.TurnedOff;
            Close();
        };

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.RightToLeft,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0, Px(center ? 20 : 14), 0, 0),
        };
        buttons.Controls.Add(skipButton);
        buttons.Controls.Add(snoozeButton);
        buttons.Controls.Add(turnOffButton);

        var text = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = Padding.Empty,
        };
        if (!center)
        {
            // Ortadaki pencerenin başlık çubuğunda uygulama adı zaten yazıyor.
            text.Controls.Add(title);
        }

        text.Controls.Add(messageLabel);

        _root = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2,
            Location = new Point(Padding.Left, Padding.Top),
            Margin = Padding.Empty,
        };
        _root.Controls.Add(picture, 0, 0);
        _root.Controls.Add(text, 1, 0);
        _root.Controls.Add(buttons, 0, 1);
        _root.SetColumnSpan(buttons, 2);
        Controls.Add(_root);

        CancelButton = skipButton;

        if (!center)
        {
            _lifetimeTimer = new System.Windows.Forms.Timer { Interval = 500 };
            _lifetimeTimer.Tick += (_, _) => OnLifetimeTick();
        }
    }

    /// <summary>Gösterildiğinde odağı almasın; kullanıcı ne yapıyorsa yapmaya devam etsin.</summary>
    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WsExTopmost;
            if (_mode == DisplayMode.Corner)
            {
                cp.ExStyle |= WsExToolWindow; // Alt+Tab listesinde görünmesin.
                cp.ClassStyle |= CsDropShadow;
            }

            return cp;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var preferred = _root.GetPreferredSize(Size.Empty);
        ClientSize = new Size(preferred.Width + Padding.Horizontal, preferred.Height + Padding.Vertical);

        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        if (_mode == DisplayMode.Corner)
        {
            int margin = Px(12);
            Location = new Point(area.Right - Width - margin, area.Bottom - Height - margin);
            _lifetimeTimer?.Start();
        }
        else
        {
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Ortadaki pencerenin X düğmesi "Atla" ile aynı anlama gelir.
        if (e.CloseReason == CloseReason.UserClosing && Result == PopupResult.None && _mode == DisplayMode.Center)
        {
            Result = PopupResult.Skipped;
        }

        base.OnFormClosing(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_mode == DisplayMode.Corner)
        {
            using var pen = new Pen(_border);
            e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }
    }

    private void OnLifetimeTick()
    {
        // Fare kartın üzerindeyken okunuyordur; süre işlemesin.
        if (Bounds.Contains(Cursor.Position))
        {
            _remaining = CornerLifetime;
            return;
        }

        _remaining -= TimeSpan.FromMilliseconds(_lifetimeTimer!.Interval);
        if (_remaining <= TimeSpan.Zero)
        {
            Close();
        }
    }

    private Button CreateButton(string text, Color back, Color fore, Color border)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = back,
            ForeColor = fore,
            Padding = new Padding(Px(8), Px(2), Px(8), Px(2)),
            Margin = new Padding(Px(8), 0, 0, 0),
            UseVisualStyleBackColor = false,
            Cursor = Cursors.Hand,
        };
        button.FlatAppearance.BorderColor = border;
        return button;
    }

    private int Px(int logical) => LogicalToDeviceUnits(logical);

    private static bool IsDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _lifetimeTimer?.Dispose();
            _titleFont.Dispose();
            _messageFont.Dispose();
            _eye.Dispose();
        }
    }
}
