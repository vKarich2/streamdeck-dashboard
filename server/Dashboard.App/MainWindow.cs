using System.Drawing.Drawing2D;
using Dashboard.Core;

namespace Dashboard.App;

/// <summary>
/// Shows where to open the panel and the pairing code. Minimizing hides it in the tray, closing it ends the program.
/// Colors repeat web/src/app.css.
/// </summary>
internal sealed class MainWindow : Form
{
    private static readonly Color Page = ColorTranslator.FromHtml("#f9f5e9");
    private static readonly Color Paper = ColorTranslator.FromHtml("#f6f0e4");
    private static readonly Color Ink = ColorTranslator.FromHtml("#050e18");
    private static readonly Color Yellow = ColorTranslator.FromHtml("#f9db1f");
    private static readonly Color Green = ColorTranslator.FromHtml("#1bdb72");
    private static readonly Color Red = ColorTranslator.FromHtml("#fa4340");
    private static readonly TimeSpan AddressCheck = TimeSpan.FromSeconds(5);

    private readonly int _port;
    private readonly Pairing _pairing;
    private readonly PanelHub _hub;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 500 };

    private readonly Card _status = new() { Bounds = new(296, 24, 160, 36) };
    private readonly Label _statusText = Line("", 9, bold: true);
    private readonly Label _address = Line("", 17, bold: true);
    private readonly Card _codeCard = new() { BackColor = Paper, Bounds = new(24, 226, 432, 156) };
    private readonly Label _code = Line("", 38, bold: true);
    private readonly Label _codeNote = Line("", 9);

    private DateTime _codeEnds;
    private DateTime _addressChecked;

    public MainWindow(int port, Pairing pairing, PanelHub hub, Action openHere)
    {
        (_port, _pairing, _hub) = (port, pairing, hub);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(480, 510);
        Text = "Dashboard";
        BackColor = Page;
        ForeColor = Ink;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        var title = Line("DASHBOARD", 20, bold: true);
        title.Bounds = new(18, 18, 270, 48);

        _statusText.Bounds = new(4, 4, 148, 24);
        _statusText.TextAlign = ContentAlignment.MiddleCenter;
        _status.Controls.Add(_statusText);

        var addressCard = new Card { BackColor = Yellow, Bounds = new(24, 80, 432, 134) };
        var addressTitle = Line("1. Открой на планшете в той же сети", 10);
        addressTitle.Bounds = new(14, 10, 400, 24);
        _address.Bounds = new(12, 36, 404, 84);
        addressCard.Controls.AddRange([addressTitle, _address]);

        var codeTitle = Line("2. Введи код", 10);
        codeTitle.Bounds = new(14, 10, 400, 24);
        _code.Bounds = new(8, 34, 408, 78);
        _codeNote.Bounds = new(14, 114, 400, 24);
        _codeCard.Controls.AddRange([codeTitle, _code, _codeNote]);

        var open = Button("Открыть здесь", new(24, 398, 208, 40), openHere);
        var renew = Button("Новый код", new(248, 398, 208, 40), NewCode);

        var hint = Line("Свернуть: окно уйдёт в трей, сервер продолжит работать.\nЗакрыть: сервер остановится, планшет отключится.", 9);
        hint.Bounds = new(20, 454, 440, 44);

        Controls.AddRange([title, _status, addressCard, _codeCard, open, renew, hint]);
        ResumeLayout();

        _timer.Tick += (_, _) => Update(DateTime.UtcNow);
    }

    /// <summary>Shows the window with a working code, wherever it was before.</summary>
    public void Reveal()
    {
        _addressChecked = default;
        Update(DateTime.UtcNow);
        _timer.Start();
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState != FormWindowState.Minimized) return;
        // Nobody sees the code now, so stop renewing it.
        _timer.Stop();
        Hide();
    }

    private void NewCode()
    {
        var code = _pairing.NewCode();
        _codeEnds = DateTime.UtcNow + Pairing.CodeLifetime;
        _code.Text = $"{code[..3]} {code[3..]}";
        Update(DateTime.UtcNow);
    }

    private void Update(DateTime now)
    {
        var connected = _hub.PanelCount > 0;
        _statusText.Text = connected ? "Панель подключена" : "Жду подключения";
        _status.BackColor = connected ? Green : Paper;

        var state = _pairing.State;
        // The code on screen is not ours to show if it was never made here.
        if (state == CodeState.None || (state == CodeState.Active && _code.Text.Length == 0)) { NewCode(); return; }
        var blocked = state == CodeState.Blocked;
        _codeCard.BackColor = blocked ? Red : Paper;
        if (blocked) _code.Text = "––– –––";
        var left = _codeEnds - now;
        _codeNote.Text = blocked
            ? "Пять неверных попыток. Нажми «Новый код»."
            : $"Подходит один раз. Сменится через {Math.Max(0, (int)left.TotalMinutes)}:{Math.Max(0, left.Seconds):00}";

        if (now - _addressChecked < AddressCheck) return;
        _addressChecked = now;
        var addresses = LocalNetwork.Addresses().Take(3).Select(a => $"http://{a}:{_port}").ToArray();
        _address.Text = addresses.Length > 0
            ? string.Join("\n", addresses)
            : "Сеть не найдена.\nПроверь Wi-Fi или кабель.";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }

    private static Label Line(string text, float size, bool bold = false) => new()
    {
        Text = text,
        Font = new Font(bold ? "Segoe UI Black" : "Segoe UI Semibold", size),
        BackColor = Color.Transparent,
        UseMnemonic = false,
    };

    private static Button Button(string text, Rectangle bounds, Action click)
    {
        var button = new Button
        {
            Text = text,
            Bounds = bounds,
            Font = new Font("Segoe UI Black", 10),
            FlatStyle = FlatStyle.Flat,
            BackColor = Ink,
            ForeColor = Paper,
        };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>A flat block with an outline and a hard shadow.</summary>
    private sealed class Card : Panel
    {
        private Color _fill = Page;

        public Card() => SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

        public override Color BackColor
        {
            get => _fill;
            set
            {
                if (_fill == value) return;
                _fill = value;
                Invalidate(true);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var scale = DeviceDpi / 96f;
            var (line, shadow) = (2 * scale, 5 * scale);
            var g = e.Graphics;
            g.Clear(Page);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new RectangleF(line / 2, line / 2, Width - shadow - line, Height - shadow - line);
            using var ink = new SolidBrush(Ink);
            using var fill = new SolidBrush(_fill);
            using var pen = new Pen(Ink, line);
            using (var back = Rounded(box with { X = box.X + shadow, Y = box.Y + shadow }, 6 * scale))
            {
                g.FillPath(ink, back);
                g.DrawPath(pen, back);
            }
            using var front = Rounded(box, 6 * scale);
            g.FillPath(fill, front);
            g.DrawPath(pen, front);
        }

        private static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
