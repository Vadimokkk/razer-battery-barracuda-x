using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RazerBatteryApp
{
    internal sealed class BatteryMiniWindow : Form
    {
        readonly Action refreshAction;
        readonly Action openAction;
        readonly Label header;
        readonly Label mode;
        readonly Label level;
        readonly Label status;
        readonly Label detail;
        readonly MiniBatteryBar batteryBar;
        bool dragging;
        Point dragStart;
        Point windowStart;

        public event Action<Point> LocationSaved;

        readonly Color background = Color.FromArgb(11, 16, 28);
        readonly Color border = Color.FromArgb(48, 63, 91);
        readonly Color mint = Color.FromArgb(67, 220, 151);
        readonly Color blue = Color.FromArgb(82, 176, 255);
        readonly Color muted = Color.FromArgb(138, 155, 186);

        public BatteryMiniWindow(Action refreshAction, Action openAction)
        {
            this.refreshAction = refreshAction;
            this.openAction = openAction;
            Text = "Razer Battery · мини-панель";
            ClientSize = new Size(312, 140);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = background;
            ForeColor = Color.FromArgb(239, 245, 255);
            Font = new Font("Segoe UI", 9f);
            DoubleBuffered = true;

            header = AddLabel("RAZER  ·  BARRACUDA X", 16, 9, 176, 21, 8.5f, FontStyle.Bold, muted);
            mode = AddLabel("2,4 ГГЦ", 198, 10, 87, 20, 8f, FontStyle.Bold, mint);
            mode.TextAlign = ContentAlignment.MiddleRight;
            level = AddLabel("—%", 16, 29, 132, 51, 35f, FontStyle.Bold, Color.FromArgb(239, 245, 255));
            status = AddLabel("ЖДУ ДОНГЛ", 151, 43, 136, 23, 9f, FontStyle.Bold, muted);
            batteryBar = new MiniBatteryBar { Location = new Point(17, 83), Size = new Size(278, 7), BackColor = Color.FromArgb(30, 42, 64) };
            detail = AddLabel("Подключи гарнитуру через 2,4 ГГц", 17, 99, 231, 25, 8f, FontStyle.Regular, muted);
            detail.AutoEllipsis = true;

            Button refresh = new Button
            {
                Text = "↻",
                Location = new Point(253, 98),
                Size = new Size(27, 25),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(22, 33, 52),
                ForeColor = mint,
                Font = new Font("Segoe UI Symbol", 12f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            refresh.FlatAppearance.BorderColor = border;
            refresh.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 48, 67);
            refresh.Click += delegate { if (this.refreshAction != null) this.refreshAction(); };
            Controls.Add(refresh);

            Button close = new Button
            {
                Text = "×",
                Location = new Point(285, 6),
                Size = new Size(20, 21),
                FlatStyle = FlatStyle.Flat,
                BackColor = background,
                ForeColor = muted,
                Font = new Font("Segoe UI", 11f),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            close.FlatAppearance.BorderSize = 0;
            close.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 54, 72);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            AttachDrag(this);
            AttachDrag(header);
            AttachDrag(mode);
            AttachDrag(level);
            AttachDrag(status);
            AttachDrag(detail);
            AttachDrag(batteryBar);
        }

        Label AddLabel(string text, int x, int y, int width, int height, float size, FontStyle style, Color color)
        {
            Label label = new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, height),
                Font = new Font("Segoe UI", size, style),
                ForeColor = color,
                BackColor = Color.Transparent,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(label);
            return label;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), 13))
            using (Pen pen = new Pen(border))
                e.Graphics.DrawPath(pen, path);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateRoundedRegion();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateRoundedRegion();
        }

        void UpdateRoundedRegion()
        {
            if (Width < 2 || Height < 2) return;
            using (GraphicsPath path = RoundedRectangle(new Rectangle(0, 0, Width, Height), 13))
                Region = new Region(path);
        }

        internal static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int diameter = radius * 2;
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        void AttachDrag(Control control)
        {
            control.Cursor = Cursors.SizeAll;
            control.MouseDown += DragMouseDown;
            control.MouseMove += DragMouseMove;
            control.MouseUp += DragMouseUp;
            if (control is Label)
                control.DoubleClick += delegate { if (openAction != null) openAction(); };
        }

        void DragMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            dragging = true;
            dragStart = Cursor.Position;
            windowStart = Location;
        }

        void DragMouseMove(object sender, MouseEventArgs e)
        {
            if (!dragging || (Control.MouseButtons & MouseButtons.Left) == 0) return;
            Point current = Cursor.Position;
            Location = new Point(windowStart.X + current.X - dragStart.X, windowStart.Y + current.Y - dragStart.Y);
        }

        void DragMouseUp(object sender, MouseEventArgs e)
        {
            if (!dragging) return;
            dragging = false;
            Action<Point> handler = LocationSaved;
            if (handler != null) handler(Location);
        }

        public void SetBusy(bool busy)
        {
            if (busy) status.Text = "ОБНОВЛЯЮ…";
        }

        public void SetReading(RazerBarracudaBattery.BatteryResult reading, CachedReading cached, DrainEstimate estimate)
        {
            if (reading == null) return;
            bool fresh = reading.Percent >= 0 && (reading.State == "online" || reading.State == "bluetooth" || reading.State == "charging");
            bool charging = reading.Charging || reading.State == "charging";
            bool stale = !fresh && cached != null;
            int percent = fresh ? reading.Percent : stale ? cached.Percent : -1;
            bool exact = fresh ? reading.Exact : stale && cached.Exact;

            level.Text = percent < 0 ? "—%" : String.Format("{0}{1}%", exact ? "" : "~", percent);
            mode.Text = charging ? "⚡ ЗАРЯДКА" : reading.State == "bluetooth" ? "BLUETOOTH" : "2,4 ГГЦ";
            mode.ForeColor = charging ? blue : reading.State == "offline" || reading.State == "headset-off" ? muted : mint;
            status.Text = charging ? "ИДЁТ ЗАРЯДКА" : fresh ? "НАУШНИКИ НА СВЯЗИ" : stale ? "ПОСЛЕДНИЙ ЗАМЕР" : "НЕТ СИГНАЛА";
            status.ForeColor = charging ? blue : fresh ? mint : muted;
            batteryBar.SetLevel(percent, charging);

            if (percent >= 0 && percent <= 20) level.ForeColor = Color.FromArgb(255, 104, 119);
            else if (charging) level.ForeColor = blue;
            else level.ForeColor = Color.FromArgb(239, 245, 255);

            if (charging)
                detail.Text = stale ? "Идёт зарядка · показан последний уровень" : "Кабель подключён · уровень от донгла";
            else if (fresh && estimate != null)
                detail.Text = "~" + FormatHours(estimate.RemainingHours) + " осталось  ·  " + estimate.PercentPerHour.ToString("N1") + "%/ч";
            else if (fresh)
                detail.Text = "Точный уровень через USB-донгл 2,4 ГГц";
            else if (stale)
                detail.Text = "Сохранённый заряд · " + AgeText(DateTime.Now - cached.Time) + " назад";
            else
                detail.Text = "Подключи гарнитуру через Bluetooth или донгл";
        }

        static string FormatHours(double hours)
        {
            int minutes = Math.Max(1, (int)Math.Round(hours * 60.0));
            if (minutes < 60) return minutes + " мин";
            int wholeHours = minutes / 60;
            int rest = minutes % 60;
            if (wholeHours >= 24) return (wholeHours / 24) + " д " + (wholeHours % 24) + " ч";
            return rest >= 10 ? wholeHours + " ч " + (rest / 10 * 10) + " мин" : wholeHours + " ч";
        }

        static string AgeText(TimeSpan age)
        {
            if (age.TotalMinutes < 1) return "меньше минуты";
            if (age.TotalHours < 1) return Math.Max(1, (int)age.TotalMinutes) + " мин";
            if (age.TotalDays < 1) return Math.Max(1, (int)age.TotalHours) + " ч";
            return Math.Max(1, (int)age.TotalDays) + " дн.";
        }
    }

    internal sealed class MiniBatteryBar : Control
    {
        int percent = -1;
        bool charging;

        public MiniBatteryBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetLevel(int value, bool isCharging)
        {
            percent = Math.Max(-1, Math.Min(100, value));
            charging = isCharging;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath background = BatteryMiniWindow.RoundedRectangle(bounds, Math.Max(2, Height / 2)))
            using (SolidBrush track = new SolidBrush(Color.FromArgb(30, 42, 64)))
                e.Graphics.FillPath(track, background);
            if (percent < 0) return;
            int width = Math.Max(2, (Width - 2) * percent / 100);
            Rectangle fillBounds = new Rectangle(1, 1, width, Math.Max(1, Height - 2));
            Color fill = charging ? Color.FromArgb(82, 176, 255) : percent <= 20 ? Color.FromArgb(255, 104, 119) : Color.FromArgb(67, 220, 151);
            using (GraphicsPath foreground = BatteryMiniWindow.RoundedRectangle(fillBounds, Math.Max(1, Height / 2)))
            using (SolidBrush brush = new SolidBrush(fill))
                e.Graphics.FillPath(brush, foreground);
        }
    }
}
