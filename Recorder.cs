using System;
using System.IO;
using System.Drawing.Drawing2D;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.Wave;
using NAudio.CoreAudioApi;
class Boot
{
    public static void Install()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
        {
            if (!e.Name.StartsWith("NAudio,"))
                return null;
            using (var stream = typeof(Boot).Assembly.GetManifestResourceStream("NAudio.dll")) using (
                var reader = new BinaryReader(
                    stream)) return System.Reflection.Assembly.Load(reader.ReadBytes((int)stream.Length));
        };
    }
    [STAThread]
    static void Main()
    {
        Install();
        Recorder.Run();
    }
}
class Sound
{
    WasapiCapture device;
    FileStream output;
    Stopwatch clock = new Stopwatch();
    public string path, input;
    public Exception failure;
    public Sound(bool system)
    {
        device = system ? new WasapiLoopbackCapture() : new WasapiCapture();
        var fmt = device.WaveFormat;
        path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".pcm");
        input = " -f f32le -ar " + fmt.SampleRate + " -ac " + fmt.Channels + " -i \"" + path + "\"";
        output = File.Create(path);
        device.DataAvailable += (sender, e) =>
        {
            lock (output)
            {
                if (!output.CanWrite)
                    return;
                long gap = (long)(clock.Elapsed.TotalSeconds * fmt.SampleRate) * fmt.BlockAlign - output.Position -
                           e.BytesRecorded;
                if (gap > fmt.AverageBytesPerSecond / 10)
                    output.Seek(gap, SeekOrigin.Current);
                output.Write(e.Buffer, 0, e.BytesRecorded);
            }
        };
        device.RecordingStopped += (sender, e) =>
        {
            if (e.Exception != null)
                failure = e.Exception;
        };
    }
    public void Start()
    {
        clock.Start();
        device.StartRecording();
    }
    public void Close()
    {
        device.StopRecording();
        device.Dispose();
        lock (output)
        {
            if (output.Length == 0)
                output.Write(new byte[4096], 0, 4096);
            output.Dispose();
        }
    }
}
class Selector : Form
{
    Point a;
    public Rectangle area;
    public Selector()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = SystemInformation.VirtualScreen;
        BackColor = Color.Black;
        Opacity = .45;
        TopMost = true;
        DoubleBuffered = true;
        Cursor = Cursors.Cross;
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape)
                Close();
        };
        MouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Right)
                Close();
            else
                a = e.Location;
        };
        MouseMove += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                area = new Rectangle(Math.Min(a.X, e.X), Math.Min(a.Y, e.Y), Math.Abs(a.X - e.X) & ~1,
                                     Math.Abs(a.Y - e.Y) & ~1);
                Invalidate();
            }
        };
        MouseUp += (s, e) =>
        {
            if (e.Button == MouseButtons.Left && area.Width >= 32 && area.Height >= 32)
            {
                area.Offset(Left, Top);
                DialogResult = DialogResult.OK;
            }
        };
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using (var f = new Font("Microsoft YaHei UI", 15, FontStyle.Bold))
        {
            if (area.Width == 0)
                g.DrawString("拖动鼠标框选录制区域    /    Esc 取消", f, Brushes.White,
                             PointToClient(Screen.PrimaryScreen.Bounds.Location) + new Size(48, 48));
            else
            {
                g.FillRectangle(Brushes.LightSkyBlue, area);
                using (var pen = new Pen(Color.White, 4)) g.DrawRectangle(pen, area);
                g.DrawString(area.Width + " × " + area.Height, f, Brushes.White, area.X, Math.Max(0, area.Y - 34));
            }
        }
    }
}

class Ink : Button
{
    public static Color Base = Color.FromArgb(12, 14, 21), Gray = Color.FromArgb(31, 36, 49),
                        Red = Color.FromArgb(216, 42, 61);
    public static System.Drawing.Drawing2D.GraphicsPath Round(int x, int y, int w, int h, int d)
    {
        var p = new System.Drawing.Drawing2D.GraphicsPath();
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    public Ink()
    {
        DoubleBuffered = true;
        UseVisualStyleBackColor = false;
    }
    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Invalidate();
    }
    void Hero(Graphics g, bool hover)
    {
        bool area = Text == "框选区域";
        Color light = !Enabled ? Color.Gray : area ? Color.FromArgb(81, 212, 255) : Color.FromArgb(255, 74, 91);
        Color edge = area ? Color.FromArgb(16, 45, 76) : Color.FromArgb(88, 21, 40);
        using (var card = Round(1, 1, Width - 3, Height - 3, 32))
        {
            g.SetClip(card);
            using (var grad =
                       new LinearGradientBrush(ClientRectangle, Enabled ? edge : Gray, Color.FromArgb(18, 20, 31), 65f))
                g.FillRectangle(grad, ClientRectangle);
            using (var dot = new SolidBrush(Color.FromArgb(50, light))) for (int i = 7; i < Width;
                                                                             i += 10) for (int j = 8; j < 88; j += 10)
                g.FillEllipse(dot, i, j, 1.3f, 1.3f);
            for (int i = 0; i < 22; i++)
            {
                using (var p = new Pen(Color.FromArgb(45 + i * 3, light), .9f))
                {
                    float h = hover ? 6 : 0;
                    g.DrawBezier(p, -10, 50 + i * 1.7f, 62, 126 - i * 3 - h, 135, -20 + i * 5 + h, Width + 5,
                                 46 + i * 1.7f);
                }
            }
            using (var glow = new GraphicsPath())
            {
                glow.AddEllipse(22, -24, 158, 144);
                using (var b = new PathGradientBrush(glow))
                {
                    b.CenterColor = Color.FromArgb(hover ? 172 : 110, light);
                    b.SurroundColors = new[] { Color.Transparent };
                    g.FillPath(b, glow);
                }
            }
            using (var fade = new LinearGradientBrush(new Rectangle(0, 58, Width, 74), Color.Transparent,
                                                      Color.FromArgb(245, 14, 17, 26), 90f))
                g.FillRectangle(fade, 0, 58, Width, 72);
            if (hover && MouseButtons == MouseButtons.Left)
                g.TranslateTransform(0, 2);
            using (var box = Round(74, 24, 54, 36, 9)) using (var p = new Pen(Color.FromArgb(205, light), 2))
            {
                g.FillPath(Brushes.Black, box);
                if (area)
                    p.DashPattern = new float[] { 2, 2 };
                g.DrawPath(p, box);
                if (area)
                {
                    foreach (int x in new[] { 74, 128 })
                        foreach (int y in new[] { 24, 60 })
                            g.FillRectangle(Brushes.White, x - 3, y - 3, 6, 6);
                    g.FillPolygon(Brushes.White, new Point[] { new Point(97, 34), new Point(97, 51), new Point(102, 47),
                                                               new Point(106, 54), new Point(110, 52),
                                                               new Point(106, 45), new Point(113, 45) });
                }
                else
                {
                    g.DrawLine(p, 101, 61, 101, 66);
                    g.DrawLine(p, 88, 67, 114, 67);
                    using (var b = new SolidBrush(light))
                    {
                        if (Text == "暂停录制")
                        {
                            g.FillRectangle(b, 94, 35, 5, 15);
                            g.FillRectangle(b, 103, 35, 5, 15);
                        }
                        else
                            g.FillEllipse(b, 93, 34, 16, 16);
                    }
                }
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 78, Width, 34), Enabled ? Color.White : Color.Gray,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            g.ResetTransform();
            g.ResetClip();
            using (var p = new Pen(Color.FromArgb(hover || Focused && ShowFocusCues ? 245 : 124, light), hover ? 2 : 1))
                g.DrawPath(p, card);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Text == "更改" ? Color.FromArgb(34, 34, 38) : Parent.BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        bool hover = Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
        if (Height > 100)
        {
            Hero(g, hover);
            return;
        }
        Color c = Enabled ? BackColor : Color.FromArgb(34, 34, 38);
        if (hover)
            c = MouseButtons == MouseButtons.Left ? ControlPaint.Dark(c) : ControlPaint.Light(c, .12f);
        using (var shape = Round(1, 1, Width - 3, Height - 3, Height > 45 ? 26 : 18)) using (
            var brush = new System.Drawing.Drawing2D.LinearGradientBrush(
                ClientRectangle, ControlPaint.Light(c, .09f), c,
                90f)) using (var pen = new Pen(Color.FromArgb(Focused && ShowFocusCues ? 190 : 32, Color.White)))
        {
            g.FillPath(brush, shape);
            g.DrawPath(pen, shape);
        }
        int x = 0;
        Color fg = Enabled ? Color.WhiteSmoke : Color.Gray;
        if (Text == "打开录屏文件夹")
        {
            using (var p = new Pen(Color.FromArgb(182, 198, 223), 1.6f))
            {
                g.DrawPolygon(p, new Point[] { new Point(24, 17), new Point(31, 17), new Point(34, 20),
                                               new Point(42, 20), new Point(42, 31), new Point(24, 31) });
                g.DrawLine(p, 24, 22, 42, 22);
                g.DrawLines(p, new Point[] { new Point(386, 19), new Point(391, 24), new Point(386, 29) });
            }
        }
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, Width - x, Height), fg,
                              TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
class Switch : CheckBox
{
    public Switch()
    {
        AutoSize = false;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var p = Ink.Round(0, 8, 40, 22, 22)) using (
            var b = new SolidBrush(Checked && Enabled ? Ink.Red : Color.FromArgb(73, 73, 80))) g.FillPath(b, p);
        g.FillEllipse(Enabled ? Brushes.White : Brushes.Gray, Checked ? 21 : 3, 11, 16, 16);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(50, 0, Width - 50, 38),
                              Enabled ? Color.WhiteSmoke : Color.Gray,
                              TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, ClientRectangle, Color.White, BackColor);
    }
}
sealed class LiveClock : Label
{
    public string audio;
    public bool paused, pending;
    public LiveClock()
    {
        DoubleBuffered = true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color light = paused ? Color.FromArgb(93, 215, 255) : Color.FromArgb(255, 71, 96);
        for (int i = 0; i < 13; i++)
            using (var p = new Pen(Color.FromArgb(32 + i * 3, light)))
                g.DrawBezier(p, -4, 14 + i * 2, 22, 60 - i, 38, 5 + i * 2, 63, 38 + i);
        for (int r = 20; r > 7; r -= 2)
            using (var b = new SolidBrush(Color.FromArgb(14, light))) g.FillEllipse(b, 29 - r, 28 - r, r * 2, r * 2);
        using (var b = new SolidBrush(light)) using (var pen = new Pen(light, 1.6f))
        {
            g.FillEllipse(Brushes.Black, 15, 14, 28, 28);
            g.DrawEllipse(pen, 15, 14, 28, 28);
            if (paused)
            {
                g.FillRectangle(b, 24, 22, 3, 12);
                g.FillRectangle(b, 31, 22, 3, 12);
            }
            else
                g.FillEllipse(b, 22, 21, 14, 14);
        }
        using (var digits = new Font("Consolas", 16, FontStyle.Bold)) using (
            var small = new Font("Microsoft YaHei UI", 8, FontStyle.Bold))
        {
            TextRenderer.DrawText(g, Text, digits, new Point(57, 1), Color.White);
            TextRenderer.DrawText(g,
                                  pending  ? "处理中"
                                  : paused ? "已暂停"
                                           : "录制中",
                                  small, new Point(59, 30), light);
            TextRenderer.DrawText(g, "·  " + audio, small, new Point(103, 30), Color.FromArgb(174, 192, 216));
        }
    }
}
sealed class BarKey : Button
{
    public BarKey()
    {
        DoubleBuffered = true;
    }
    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Ink.Base);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool end = Text == "停止", hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
        var c = end ? Color.FromArgb(255, 81, 105) : Color.FromArgb(80, 207, 255);
        using (var shape = Ink.Round(1, 1, Width - 3, Height - 3, 20)) using (
            var fill = new LinearGradientBrush(
                ClientRectangle, Color.FromArgb(hover ? 119 : 79, c), Color.FromArgb(24, c),
                65f)) using (var edge = new Pen(Color.FromArgb(hover ? 255 : 130, c))) using (var b = new SolidBrush(c))
        {
            g.FillPath(fill, shape);
            g.DrawPath(edge, shape);
            if (end)
            {
                using (var square = Ink.Round(14, 15, 12, 12, 4)) g.FillPath(b, square);
            }
            else if (Text == "继续")
                g.FillPolygon(b, new Point[] { new Point(15, 14), new Point(26, 21), new Point(15, 28) });
            else
            {
                g.FillRectangle(b, 15, 15, 3, 12);
                g.FillRectangle(b, 22, 15, 3, 12);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(29, 0, 47, Height), Color.White,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
sealed class FloatingBar : Form
{
    [DllImport("user32.dll")]
    static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    protected override bool ShowWithoutActivation
    {
        get {
            return true;
        }
    }
    public readonly LiveClock clock = new LiveClock();
    public readonly Button pause = new BarKey(), stop = new BarKey();
    Point anchor;
    public FloatingBar(Rectangle region, Action toggle, Action finish, string audio)
    {
        DoubleBuffered = true;
        clock.audio = audio;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(362, 62);
        BackColor = Ink.Base;
        using (var clip = Ink.Round(0, 0, 362, 62, 30)) Region = new Region(clip);
        Font = new Font("Microsoft YaHei UI", 10, FontStyle.Bold, GraphicsUnit.Point);
        var bounds = Screen.FromRectangle(region).WorkingArea;
        Location = new Point(bounds.Right - Width - 20, bounds.Top + 20);
        clock.Bounds = new Rectangle(2, 3, 180, 56);
        clock.TextAlign = ContentAlignment.MiddleCenter;
        clock.Cursor = Cursors.SizeAll;
        clock.MouseDown += (sender, e) =>
        { anchor = new Point(e.X + clock.Left, e.Y + clock.Top); };
        clock.MouseMove += (sender, e) =>
        {
            if (e.Button != MouseButtons.Left)
                return;
            var b = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(Math.Max(b.Left, Math.Min(b.Right - Width, Cursor.Position.X - anchor.X)),
                                 Math.Max(b.Top, Math.Min(b.Bottom - Height, Cursor.Position.Y - anchor.Y)));
        };
        Paint += (sender, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var outline = Ink.Round(1, 1, 359, 59, 28)) using (var p = new Pen(Color.FromArgb(83, 96, 122)))
                e.Graphics.DrawPath(p, outline);
        };
        Controls.Add(clock);
        foreach (Button button in new[] { pause, stop })
        {
            button.Bounds = new Rectangle(button == pause ? 184 : 270, 10, 82, 42);
            button.ForeColor = Color.White;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.Cursor = Cursors.Hand;
            Controls.Add(button);
        }
        stop.Text = "停止";
        stop.BackColor = Ink.Red;
        pause.Click += delegate
        {
            toggle();
        };
        stop.Click += delegate
        {
            finish();
        };
        FormClosing += (sender, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                finish();
            }
        };
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SetWindowDisplayAffinity(Handle, 17);
    }
    public void WaitForSegment()
    {
        clock.pending = true;
        clock.Invalidate();
        pause.Enabled = false;
    }
    public void UpdateTime(bool paused, string elapsed)
    {
        if (clock.pending)
        {
            clock.pending = false;
            clock.Invalidate();
            pause.Enabled = true;
        }
        clock.ForeColor = paused ? Color.Silver : Color.White;
        if (clock.paused != paused)
        {
            clock.paused = paused;
            clock.Invalidate();
        }
        clock.Text = elapsed;
        if (pause.Text != (paused ? "继续" : "暂停"))
            Invalidate();
        pause.Text = paused ? "继续" : "暂停";
        pause.BackColor = Ink.Gray;
    }
}
sealed class RateBox : Panel
{
    readonly NumericUpDown input;
    int hover;
    public RateBox(NumericUpDown field)
    {
        DoubleBuffered = true;
        input = field;
        BackColor = Ink.Base;
        var clip = new Panel { Bounds = new Rectangle(32, 7, 46, 21), BackColor = Ink.Gray };
        input.BorderStyle = BorderStyle.None;
        input.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        input.SetBounds(0, 0, 46 + SystemInformation.VerticalScrollBarWidth, 21);
        input.AccessibleName = "自定义帧率";
        clip.Controls.Add(input);
        Controls.Add(clip);
        input.Enter += delegate
        {
            Invalidate();
        };
        input.Leave += delegate
        {
            Invalidate();
        };
        input.ValueChanged += delegate
        {
            Invalidate();
        };
    }
    int Side(int x)
    {
        return x < 32 ? -1 : x >= 78 ? 1 : 0;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = Side(e.X);
        if (h != hover)
        {
            hover = h;
            Cursor = h == 0 ? Cursors.IBeam : Cursors.Hand;
            Invalidate();
        }
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = 0;
        Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;
        input.Focus();
        int d = Side(e.X);
        if (d < 0)
            input.DownButton();
        if (d > 0)
            input.UpButton();
        input.Select(0, input.Text.Length);
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Ink.Round(1, 1, Width - 3, Height - 3, 18)) using (
            var fill = new SolidBrush(Ink.Gray)) using (var border =
                                                            new Pen(input.ContainsFocus ? Color.FromArgb(255, 85, 102)
                                                                                        : Color.FromArgb(66, 73, 91)))
        {
            g.FillPath(fill, path);
            g.SetClip(path);
            foreach (int side in new[] { -1, 1 })
            {
                int x = side < 0 ? 16 : 94;
                if (hover == side)
                    using (var brush =
                               new SolidBrush(MouseButtons == MouseButtons.Left ? Ink.Red : Color.FromArgb(59, 69, 90)))
                        g.FillRectangle(brush, x - 16, 0, 32, Height);
                using (var rule = new Pen(Color.FromArgb(68, 76, 95)))
                    g.DrawLine(rule, x - side * 15, 8, x - side * 15, 26);
                using (var pen = new Pen(Enabled ? Color.WhiteSmoke : Color.Gray, 1.6f))
                {
                    g.DrawLine(pen, x - 5, 17, x + 5, 17);
                    if (side > 0)
                        g.DrawLine(pen, x, 12, x, 22);
                }
            }
            g.ResetClip();
            g.DrawPath(border, path);
        }
    }
}
partial class Recorder : Form
{
    RateBox rateBox;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int key, ref int value, int size);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = 1;
        DwmSetWindowAttribute(Handle, 20, ref dark, 4);
        int caption = ColorTranslator.ToWin32(Ink.Base), foreground = ColorTranslator.ToWin32(Color.WhiteSmoke);
        DwmSetWindowAttribute(Handle, 35, ref caption, 4);
        DwmSetWindowAttribute(Handle, 36, ref foreground, 4);
        DwmSetWindowAttribute(Handle, 34, ref caption, 4);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var font = new Font("Microsoft YaHei UI", 9)) using (
            var key = new Font("Consolas", 9, FontStyle.Bold)) for (int i = 0; i < 2; i++)
        {
            int x = i == 0 ? 69 : 255;
            using (var shape = Ink.Round(x, 285, 32, 21, 8)) using (var b = new SolidBrush(Ink.Gray))
                g.FillPath(b, shape);
            TextRenderer.DrawText(g, i == 0 ? "F7" : "F8", key, new Point(x + 6, 288), Color.WhiteSmoke);
            TextRenderer.DrawText(g, i == 0 ? "暂停 / 继续" : "停止并保存", font, new Point(x + 39, 286),
                                  Color.FromArgb(161, 175, 198));
        }
        using (var path = Ink.Round(24, 538, 416, 48, 20)) using (
            var brush = new SolidBrush(Color.FromArgb(34, 34, 38))) g.FillPath(brush, path);
        using (var pen = new Pen(Color.FromArgb(52, 52, 58))) g.DrawLine(pen, 25, 317, 439, 317);
    }

    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr h, int id);
    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "轻录屏"), file, err = "";
    Button full, part, action;
    Label status = new Label();
    Process p;
    bool stopping, hot, quit;
    Stopwatch watch = new Stopwatch();
    Timer timer = new Timer { Interval = 250 };
    Button Make(string name, int x, int y, int w, Color c)
    {
        var b = new Ink { Text = name,
                          Bounds = new Rectangle(x, y, w, 52),
                          FlatStyle = FlatStyle.Flat,
                          BackColor = c,
                          ForeColor = Color.White,
                          Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0;
        Controls.Add(b);
        return b;
    }
    int fps = 60;
    Button settings;
    NumericUpDown custom = new NumericUpDown { Minimum = 1,
                                               Maximum = 240,
                                               Value = 60,
                                               TextAlign = HorizontalAlignment.Center,
                                               BackColor = Ink.Gray,
                                               ForeColor = Color.White,
                                               BorderStyle = BorderStyle.FixedSingle };
    bool expanded;
    void Summary()
    {
        string sound = sys.Checked ? (mic.Checked ? "双音源" : "系统声") : (mic.Checked ? "麦克风" : "静音");
        status.Text = names[resolutionIndex] + " · " + tiers[tier] + " · " + fps + " 帧 · " + sound;
    }
    void Expand(bool show)
    {
        expanded = show;
        settings.Text = show ? "收起  ∧" : "设置  ∨";
        foreach (Control c in Controls)
            if (c.Top >= 318)
                c.Visible = show;
        ClientSize = new Size(464, show ? 604 : 318);
        if (show && Visible)
        {
            var area = Screen.FromControl(this).WorkingArea;
            Top = Math.Max(area.Top, Math.Min(Top, area.Bottom - Height));
        }
        Summary();
    }

    Button fps30, fps60;
    void SetRate(int value)
    {
        if (active)
            return;
        fps = value;
        custom.Value = value;
        Summary();
        fps30.BackColor = fps == 30 ? Ink.Red : Ink.Gray;
        fps60.BackColor = fps == 60 ? Ink.Red : Ink.Gray;
    }
    readonly string[] names = { "原尺寸", "1080P", "2K", "4K", "8K" };
    readonly int[] heights = { 0, 1080, 1440, 2160, 4320 };
    Button[] sizes = new Button[5];
    readonly string[] tiers = { "标准", "高清", "超清", "无损" };
    readonly int[] captureCrf = { 23, 16, 9, 0 }, exportQp = { 28, 22, 16, 0 };
    Button[] levels = new Button[4];
    int tier = 2;
    bool Lossless
    {
        get {
            return tier == 3;
        }
    }
    bool previousSharp = true;
    void SelectTier(int value)
    {
        if (active)
            return;
        if (!Lossless)
            previousSharp = sharp.Checked;
        tier = value;
        sharp.Checked = !Lossless && previousSharp;
        sharp.Enabled = !Lossless;
        for (int i = 0; i < levels.Length; i++)
            levels[i].BackColor = i == tier ? Ink.Red : Ink.Gray;
        SelectSize(resolutionIndex);
    }
    int resolutionIndex;
    int VideoHeight
    {
        get {
            return heights[resolutionIndex];
        }
    }
    int VideoWidth
    {
        get {
            return VideoHeight * 16 / 9;
        }
    }
    bool ResizeVideo
    {
        get {
            return !live8 && resolutionIndex > 0 &&
                   (region.Width != VideoWidth || region.Height != VideoHeight || resolutionIndex == 4);
        }
    }
    void SelectSize(int index)
    {
        if (active)
            return;
        resolutionIndex = index;
        for (int i = 0; i < sizes.Length; i++)
            sizes[i].BackColor = i == resolutionIndex ? Ink.Red : Ink.Gray;
        Summary();
    }
    bool software;
    CheckBox sharp = new Switch { Text = "文字增强", Checked = true, Bounds = new Rectangle(312, 490, 136, 38) };
    CheckBox sys = new Switch { Text = "系统声音", Checked = true, Bounds = new Rectangle(26, 54, 170, 36) },
             mic = new Switch { Text = "麦克风", Bounds = new Rectangle(217, 54, 170, 36) };
    System.Collections.Generic.List<Sound> sounds = new System.Collections.Generic.List<Sound>();
    readonly Stopwatch segmentTime = new Stopwatch();
    bool merging;
    string mixed;
    static string config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                        "轻录屏", "save-path.txt");
    Button change;
    TextBox location = new TextBox();
    string PreferencesPath
    {
        get {
            return Path.Combine(Path.GetDirectoryName(config), "recording.txt");
        }
    }
    void LoadPreferences()
    {
        try
        {
            if (!File.Exists(PreferencesPath))
                return;
            var values = File.ReadAllLines(PreferencesPath);
            bool system, microphone;
            int rate;
            if (values.Length < 3 || !int.TryParse(values[0], out rate) || rate < 1 || rate > 240 ||
                !bool.TryParse(values[1], out system) || !bool.TryParse(values[2], out microphone))
                return;
            sys.Checked = system;
            mic.Checked = microphone;
            if (values.Length < 6)
                return;
            bool enhanced;
            if (values.Length >= 7 && bool.TryParse(values[6], out enhanced))
                sharp.Checked = enhanced;
            SetRate(rate);
            {
                int t = Array.IndexOf(tiers, values[4]);
                if (t >= 0)
                    SelectTier(t);
            }
            {
                int index = Array.IndexOf(names, values[3]);
                if (index >= 0)
                    SelectSize(index);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
    void SavePreferences()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(config));
            File.WriteAllLines(PreferencesPath, new[] { fps.ToString(), sys.Checked.ToString(), mic.Checked.ToString(),
                                                        names[resolutionIndex], tiers[tier], "v3",
                                                        (Lossless ? previousSharp : sharp.Checked).ToString() });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "本次设置已生效，但无法记住设置。\n" + ex.Message);
        }
    }
    void SaveLocation(string path)
    {
        Directory.CreateDirectory(path);
        using (File.Create(Path.Combine(path, Guid.NewGuid() + ".tmp"), 4096, FileOptions.DeleteOnClose))
        {
        }
        Directory.CreateDirectory(Path.GetDirectoryName(config));
        File.WriteAllText(config, path);
        location.Text = dir = path;
    }
    void ChooseLocation()
    {
        using (var picker = new FolderBrowserDialog())
        {
            picker.Description = "选择录屏视频保存文件夹";
            picker.RootFolder = Environment.SpecialFolder.Desktop;
            if (Directory.Exists(dir))
                picker.SelectedPath = dir;
            if (picker.ShowDialog(this) != DialogResult.OK)
                return;
            try
            {
                SaveLocation(picker.SelectedPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法保存此路径，请检查写入权限。\n" + ex.Message);
            }
        }
    }
    public Recorder()
    {
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Text = "轻录屏";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        DoubleBuffered = true;
        Font = new Font("Microsoft YaHei UI", 10);
        BackColor = Ink.Base;
        ForeColor = Color.WhiteSmoke;
        ClientSize = new Size(464, 318);
        status.Bounds = new Rectangle(84, 44, 247, 25);
        status.ForeColor = Color.FromArgb(175, 194, 219);
        status.Text = "原生高清   ·   MP4";
        Controls.Add(status);
        sys.Bounds = new Rectangle(26, 490, 142, 38);
        mic.Bounds = new Rectangle(174, 490, 132, 38);
        Controls.Add(sys);
        Controls.Add(mic);
        Controls.Add(sharp);
        Controls.Add(new PictureBox { Image = Image.FromStream(
                                          typeof(Recorder).Assembly.GetManifestResourceStream("Recorder.png")),
                                      Bounds = new Rectangle(24, 18, 48, 48) });
        Controls.Add(new Label { Text = "轻录屏", Font = new Font(Font.FontFamily, 14, FontStyle.Bold),
                                 Bounds = new Rectangle(82, 12, 79, 32) });
        try
        {
            if (File.Exists(config))
            {
                string saved = File.ReadAllText(config).Trim();
                if (Path.IsPathRooted(saved))
                    dir = saved;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("无法读取上次的保存路径，将使用默认目录。\n" + ex.Message);
        }
        Controls.Add(new Label { Text = "保存到", ForeColor = Color.Silver, BackColor = Color.FromArgb(34, 34, 38),
                                 Bounds = new Rectangle(36, 551, 58, 24) });
        location.BorderStyle = BorderStyle.None;
        location.Bounds = new Rectangle(98, 552, 252, 24);
        location.ReadOnly = true;
        location.Text = dir;
        location.BackColor = Color.FromArgb(34, 34, 38);
        location.ForeColor = Color.WhiteSmoke;
        Controls.Add(location);
        change = Make("更改", 362, 544, 72, Ink.Gray);
        change.Height = 36;
        change.Click += delegate
        {
            ChooseLocation();
        };
        settings = Make("设置  ∨", 337, 21, 103, Ink.Gray);
        settings.Height = 40;
        settings.Click += delegate
        {
            Expand(!expanded);
        };
        fps30 = Make("30 帧", 24, 337, 80, Ink.Gray);
        fps60 = Make("60 帧", 108, 337, 80, Ink.Gray);
        Controls.Add(
            new Label { Text = "自定义帧率", Bounds = new Rectangle(196, 343, 86, 26), ForeColor = Color.Silver });
        rateBox = new RateBox(custom) { Bounds = new Rectangle(282, 337, 110, 34) };
        Controls.Add(rateBox);
        Controls.Add(new Label { Text = "FPS", Bounds = new Rectangle(399, 343, 45, 26), ForeColor = Color.Silver });
        fps30.Height = fps60.Height = 34;
        for (int i = 0; i < sizes.Length; i++)
        {
            int idx = i;
            sizes[i] = Make(names[i], 24 + 84 * i, 390, 80, Ink.Gray);
            sizes[i].Height = 40;
            sizes[i].Click += delegate
            {
                SelectSize(idx);
                SavePreferences();
            };
        }
        for (int i = 0; i < levels.Length; i++)
        {
            int idx = i;
            levels[i] = Make(tiers[i], 24 + 105 * i, 439, 101, Ink.Gray);
            levels[i].Height = 40;
            levels[i].Click += delegate
            {
                SelectTier(idx);
                SavePreferences();
            };
        }
        SelectTier(2);
        SelectSize(3);
        SetRate(60);
        LoadPreferences();
        sharp.CheckedChanged += delegate
        {
            if (!Lossless)
                SavePreferences();
        };
        custom.ValueChanged += delegate
        {
            if (!active && fps != (int)custom.Value)
            {
                SetRate((int)custom.Value);
                SavePreferences();
            }
        };
        custom.KeyDown += (sender, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                settings.Focus();
                e.SuppressKeyPress = true;
            }
        };
        sys.CheckedChanged += delegate
        {
            Summary();
            SavePreferences();
        };
        mic.CheckedChanged += delegate
        {
            Summary();
            SavePreferences();
        };
        fps30.Click += delegate
        {
            SetRate(30);
            SavePreferences();
        };
        fps60.Click += delegate
        {
            SetRate(60);
            SavePreferences();
        };
        full = Make("全屏录制", 24, 86, 202, Ink.Red);
        part = Make("框选区域", 238, 86, 202, Ink.Gray);
        full.Height = part.Height = 128;
        full.Font = part.Font = new Font(Font.FontFamily, 12, FontStyle.Bold);
        action = Make("打开录屏文件夹", 24, 226, 416, Ink.Gray);
        action.Height = 48;
        Controls.Add(new Label { Text = "CAPTURE", Font = new Font("Consolas", 9, FontStyle.Bold),
                                 ForeColor = Color.FromArgb(255, 94, 111), Bounds = new Rectangle(162, 21, 84, 18) });
        Expand(false);
#if !STANDALONE
        Shown += async delegate { await CheckEncoder(); };
#endif
        full.Click += (s, e) =>
        {
            if (active)
                Toggle();
            else
                Begin(Screen.PrimaryScreen.Bounds);
        };
        part.Click += delegate
        {
            Hide();
            using (var d = new Selector())
            {
                if (d.ShowDialog() == DialogResult.OK)
                {
                    Show();
                    Begin(d.area);
                }
                else
                    Show();
            }
        };
        action.Click += delegate
        {
            if (active)
                Stop();
            else
                try
                {
                    Directory.CreateDirectory(dir);
                    Process.Start("explorer.exe", "\"" + dir + "\"");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message);
                }
        };
        timer.Interval = 80;
        timer.Tick += delegate
        {
            if (p.HasExited)
                Finish();
            else if (!stopping)
                Display();
        };
        FormClosing += (s, e) =>
        {
            if (active)
            {
                e.Cancel = true;
                quit = true;
                Stop();
            }
        };
    }
    bool active, paused, ending, joining, hot7;
    string folder, target, exe;
    int count;
    Rectangle region;
    FloatingBar bar;
    void HideBar()
    {
        if (bar != null)
        {
            bar.Dispose();
            bar = null;
        }
    }
    void Display()
    {
        if (stopping && !paused && !ending)
        {
            status.Text = Text = "正在继续…";
            if (bar != null)
                bar.WaitForSegment();
            return;
        }
        if (bar != null)
            bar.UpdateTime(paused, watch.Elapsed.ToString(@"hh\:mm\:ss"));
        status.Text = Text = (paused ? "已暂停  " : "录制中  ") + watch.Elapsed.ToString(@"hh\:mm\:ss");
        full.Text = paused ? "继续录制" : "暂停录制";
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312)
        {
            if (m.WParam.ToInt32() == 2)
                Toggle();
            else
                Stop();
        }
        base.WndProc(ref m);
    }
    void Toggle()
    {
        if (!active || ending || (stopping && !paused))
            return;
        paused = !paused;
        if (paused)
        {
            watch.Stop();
            if (!stopping)
                EndPart();
        }
        else if (p == null)
            Begin(region);
        else
            status.Text = Text = "正在继续…";
        Display();
    }
    [DllImport("user32.dll")]
    static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    bool desktopDuplication, live8;
#if STANDALONE
    string nvTool;
#else
    string nvTool = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                          "轻录屏", "ffmpeg-nv71.exe");
#endif
    string LiveFilter(Rectangle r)
    {
        int w = r.Width & ~1, h = r.Height & ~1;
        int units = Math.Max((w + 31) / 32, (h + 17) / 18);
        string pad = w * 9 == h * 16 ? "" : ",pad=" + (units * 32) + ":" + (units * 18) + ":(ow-iw)/2:(oh-ih)/2";
        return pad + ",hwupload_cuda,scale_cuda=7680:4320:format=yuv420p:interp_algo=lanczos,setsar=1";
    }
    // x is the original chroma, y the horizontal neighborhood mean. Keep luma intact.
    const string CleanChroma = "round(x+(128+(y-128)*clip((abs(y-128)-4)/6,0,1)-x)*clip((20-abs(y-128))/" +
                               "10,0,1)*clip((68-abs(x-128))/15,0,1)*clip((abs(x-y)-2)/5,0,1))";
    const string TextFilter =
        "format=yuv444p,split[base][local];" +
        "[local]convolution=1m='1 2 3 4 5 6 5 4 3 2 1':2m='1 2 3 4 5 6 5 4 3 2 1':1mode=row:2mode=row[ref];" +
        "[base][ref]lut2=c1='" + CleanChroma + "':c2='" + CleanChroma + "'";

    void PrepareProcess(string executable, string arguments, bool interactive)
    {
        err = "";
        p = new Process { StartInfo = new ProcessStartInfo(executable, arguments) { UseShellExecute = false,
                                                                                    CreateNoWindow = true,
                                                                                    RedirectStandardInput = interactive,
                                                                                    RedirectStandardError = true } };
        p.ErrorDataReceived += (sender, e) =>
        {
            if (e.Data == null || err.Length >= 2048)
                return;
            string line = e.Data + "\n";
            err += line.Substring(0, Math.Min(line.Length, 2048 - err.Length));
        };
    }
    void Begin(Rectangle r)
    {
#if !STANDALONE
        if (!active && !File.Exists(exe))
        {
            CheckEncoder().GetAwaiter().OnCompleted(delegate {
                if (!IsDisposed && !checking && !active && File.Exists(exe)) Begin(r);
            });
            return;
        }
#endif
        try
        {
            if (!active)
            {
                SetWindowDisplayAffinity(Handle, 17);
                desktopDuplication = Screen.AllScreens.Length == 1 && Screen.PrimaryScreen.Bounds.Contains(r);
#if STANDALONE
                exe = nvTool = BundledEncoder.Resolve();
#else
                if (exe == EncoderSetup.Target) nvTool = exe;
#endif
                live8 = resolutionIndex == 4 && !Lossless && File.Exists(nvTool);
                software = Lossless;
                region = r;
                count = 0;
                watch.Reset();
                active = true;
                Directory.CreateDirectory(dir);
                target = Path.Combine(dir, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff") + "_" +
                                               names[resolutionIndex] + "_" + tiers[tier] + ".mp4");
                folder = Directory.CreateDirectory(target + ".parts").FullName;
                hot = RegisterHotKey(Handle, 1, 0x4000, 119);
                hot7 = RegisterHotKey(Handle, 2, 0x4000, 118);
                if (!hot || !hot7)
                    MessageBox.Show((hot7 ? "" : "F7 ") + (hot ? "" : "F8 ") + "已被占用，请使用窗口按钮。");
            }
            file = Path.Combine(folder, count + ".mp4");
            string source =
                desktopDuplication
                    ? "-f lavfi -i ddagrab=framerate={6}:offset_x={0}:offset_y={1}:video_size={2}x{3}:draw_mouse=1"
                    : "-f gdigrab -framerate {6} -offset_x {0} -offset_y {1} -video_size {2}x{3} -i desktop";
            string filter = desktopDuplication ? "hwdownload,format=bgra," : "";
            filter += Lossless ? "format=rgb24" : sharp.Checked ? TextFilter : "format=yuv420p";
            if (live8)
                filter += LiveFilter(r);
            source += " -vf \"" + filter + "\"";
            string args = String.Format("-hide_banner -loglevel error -n " + source +
                                            " -an -c:v {7} -preset ultrafast -crf {8} -pix_fmt {5} -r {6} \"{4}\"",
                                        r.X, r.Y, r.Width & ~1, r.Height & ~1, file,
                                        Lossless        ? "rgb24"
                                        : sharp.Checked ? "yuv444p"
                                                        : "yuv420p",
                                        fps, Lossless ? "libx264rgb" : "libx264", captureCrf[tier]);
            if (live8)
            {
                string nvArgs = "-an -c:v hevc_nvenc -preset p1 -tune ull -rc constqp -qp " + exportQp[tier] +
                                " -bf 0 -g " + (2 * fps) + " -tag:v hvc1 -fps_mode cfr -r " + fps;
                args = String.Format("-hide_banner -loglevel error -n " + source + " " + nvArgs + " \"{4}\"", r.X, r.Y,
                                     r.Width & ~1, r.Height & ~1, file, null, fps);
            }
            PrepareProcess(live8 ? nvTool : exe, args, true);
            foreach (var level in levels)
                level.Enabled = false;
            foreach (var size in sizes)
                size.Enabled = false;
            settings.Enabled = rateBox.Enabled = custom.Enabled = fps30.Enabled = fps60.Enabled = sharp.Enabled =
                change.Enabled = sys.Enabled = mic.Enabled = part.Enabled = false;
            action.Text = "停止并保存";
            action.BackColor = Ink.Red;
            if (WindowState != FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Minimized;
                Refresh();
                System.Threading.Thread.Sleep(220);
            }
            if (sys.Checked)
                sounds.Add(new Sound(true));
            if (mic.Checked)
                sounds.Add(new Sound(false));
            foreach (var a in sounds)
                a.Start();
            p.Start();
            p.BeginErrorReadLine();
            segmentTime.Restart();
            watch.Start();
            if (bar == null)
                bar = new FloatingBar(region, Toggle, Stop,
                                      sys.Checked ? (mic.Checked ? "双音源" : "系统声")
                                                  : (mic.Checked ? "麦克风" : "静音"));
            Display();
            if (!bar.Visible)
                bar.Show();
            timer.Start();
        }
        catch (Exception ex)
        {
            foreach (var a in sounds)
                a.Close();
            Clean();
            ResetUI();
            MessageBox.Show(ex.Message);
        }
    }
    void Stop()
    {
        if (!active || ending)
            return;
        ending = true;
        HideBar();
        watch.Stop();
        full.Enabled = false;
        status.Text = Text = "正在保存…";
        if (p == null)
            Join();
        else if (!stopping)
            EndPart();
    }
    void EndPart()
    {
        stopping = true;
        try
        {
            p.StandardInput.WriteLine("q");
            p.StandardInput.Flush();
        }
        catch (IOException)
        {
        }
    }
    void Join()
    {
        try
        {
            if (count == 1 && !ResizeVideo)
            {
                File.Move(Path.Combine(folder, "0.mp4"), target);
                Done(true);
                return;
            }
            joining = stopping = true;
            string list = Path.Combine(folder, "list.txt");
            using (var writer = new StreamWriter(list, false, System.Text.Encoding.ASCII)) for (int i = 0; i < count;
                                                                                                i++)
                writer.WriteLine("file '" + i + ".mp4'");
            string options = "-c copy";
            string output = target;
            if (ResizeVideo)
            {
                WindowState = FormWindowState.Normal;
                action.Enabled = false;
                action.Text = "正在导出 " + names[resolutionIndex] + "，请稍候…";
                status.Text = Text =
                    (software ? "正在使用软件编码 " : "正在使用硬件编码 ") + names[resolutionIndex] + "…";
                output = Path.Combine(folder, software ? "cpu.mp4" : "gpu.mp4");
                string dimensions = VideoWidth + ":" + VideoHeight;
                int qp = exportQp[tier];
                options =
                    "-vf scale=" + dimensions +
                    ":force_original_aspect_ratio=decrease:force_divisible_by=2:flags=lanczos,pad=" + dimensions +
                    ":(ow-iw)/2:(oh-ih)/2,setsar=1,format=" + (Lossless ? "rgb24" : "yuv420p") + " -r " + fps +
                    (Lossless ? " -c:v libx264rgb -preset ultrafast -crf 0"
                              : (software ? " -c:v libx265 -preset ultrafast -crf " + (qp + 1) +
                                                " -x265-params log-level=error"
                                          : " -c:v hevc_amf -rc cqp -qp_i " + qp + " -qp_p " + (qp + 2)) +
                                    " -tag:v hvc1") +
                    " -c:a copy";
            }
            PrepareProcess(
                exe, "-loglevel error -n -f concat -safe 1 -i \"" + list + "\" " + options + " \"" + output + "\"",
                false);
            p.Start();
            p.BeginErrorReadLine();
            timer.Start();
        }
        catch (Exception ex)
        {
            err = ex.Message;
            Done(false);
        }
    }
    void Done(bool ok)
    {
        if (ok)
            try
            {
                for (int i = 0; i < count; i++)
                    File.Delete(Path.Combine(folder, i + ".mp4"));
                if (ResizeVideo && software)
                    File.Delete(Path.Combine(folder, "gpu.mp4"));
                File.Delete(Path.Combine(folder, "list.txt"));
                Directory.Delete(folder);
            }
            catch (IOException)
            {
            }
        ResetUI();
        Summary();
        if (ok)
            Text = "轻录屏  ·  已保存";
        else
            status.Text = "录制失败";
        if (!ok)
            MessageBox.Show("保存失败，分段目录：" + folder + "\n" + err);
        if (quit)
            Close();
    }
    void ResetUI()
    {
        action.Enabled = true;
        SetWindowDisplayAffinity(Handle, 0);
        HideBar();
        timer.Stop();
        watch.Stop();
        active = paused = ending = joining = merging = false;
        full.Text = "全屏录制";
        if (hot7)
            UnregisterHotKey(Handle, 2);
        if (hot)
            UnregisterHotKey(Handle, 1);
        if (p != null)
            p.Dispose();
        p = null;
        stopping = false;
        Text = "轻录屏";
        foreach (var level in levels)
            level.Enabled = true;
        foreach (var size in sizes)
            size.Enabled = true;
        sharp.Enabled = !Lossless;
        settings.Enabled = rateBox.Enabled = custom.Enabled = fps30.Enabled = fps60.Enabled = change.Enabled =
            sys.Enabled = mic.Enabled = full.Enabled = part.Enabled = true;
        action.Text = "打开录屏文件夹";
        action.BackColor = Ink.Gray;
        WindowState = FormWindowState.Normal;
        Activate();
    }
    void Clean()
    {
        foreach (var a in sounds)
            try
            {
                File.Delete(a.path);
            }
            catch (IOException)
            {
            }
        sounds.Clear();
    }
    void Finish()
    {
        p.WaitForExit();
        if (joining)
        {
            timer.Stop();
            if (!ResizeVideo)
            {
                Done(p.ExitCode == 0 && File.Exists(target));
                return;
            }
            string output = Path.Combine(folder, software ? "cpu.mp4" : "gpu.mp4");
            if (p.ExitCode != 0 || !File.Exists(output) || new FileInfo(output).Length < 512)
            {
                if (!software)
                {
                    software = true;
                    p.Dispose();
                    p = null;
                    Join();
                    return;
                }
                Done(false);
                return;
            }
            try
            {
                File.Move(output, target);
            }
            catch (Exception ex)
            {
                err = ex.Message;
                Done(false);
                return;
            }
            Done(true);
            return;
        }
        bool ok = p.ExitCode == 0 && File.Exists(file) && new FileInfo(file).Length > 512;
        timer.Stop();
        try
        {
            if (!ok && ((live8 && count == 0) || desktopDuplication) && !merging && !stopping &&
                (!File.Exists(file) || new FileInfo(file).Length <= 512))
            {
                if (live8 && count == 0)
                    live8 = false;
                else
                    desktopDuplication = false;
                foreach (var a in sounds)
                    a.Close();
                Clean();
                p.Dispose();
                p = null;
                watch.Stop();
                if (File.Exists(file))
                    File.Delete(file);
                Begin(region);
                return;
            }
            // Preserve an unexpected capture exit across the asynchronous audio merge.
            if (!merging && !stopping)
            {
                ending = true;
                watch.Stop();
                HideBar();
            }
            if (!merging && sounds.Count > 0)
            {
                string inputs = "";
                foreach (var a in sounds)
                {
                    a.Close();
                    inputs += a.input;
                }
                if (ok)
                {
                    stopping = merging = true;
                    mixed = file + ".mix.mp4";
                    // FFmpeg 7.1 may keep requesting silence after the copied video ends.
                    // Bound padding per segment, with a small allowance for encoder drain.
                    string pad = "apad=whole_dur=" + (segmentTime.ElapsedMilliseconds + 1000) + "ms[a]";
                    string filter =
                        sounds.Count == 2
                            ? "[1:a][2:a]amix=inputs=2:duration=longest:normalize=0,alimiter=limit=0.96," + pad
                            : "[1:a]" + pad;
                    string args = "-loglevel error -n -i \"" + file + "\"" + inputs + " -filter_complex \"" + filter +
                                  "\" -map 0:v -map [a] -c:v copy -c:a aac -ac 2 -b:a 192k -shortest \"" + mixed +
                                  "\"";
                    p.Dispose();
                    PrepareProcess(exe, args, false);
                    p.Start();
                    p.BeginErrorReadLine();
                    timer.Start();
                    return;
                }
            }
            if (merging)
            {
                if (!ok)
                    throw new Exception(err);
                File.Replace(mixed, file, null);
                foreach (var a in sounds)
                    if (a.failure != null)
                        MessageBox.Show("音频采集中断，部分声音可能缺失。" + a.failure.Message);
            }
            Clean();
        }
        catch (Exception ex)
        {
            ok = false;
            err = "合并失败，原视频保留在 " + file + "，音频临时文件保留在 " + Path.GetTempPath() + "\n" + ex.Message;
            sounds.Clear();
        }
        if (!ok)
        {
            Done(false);
            return;
        }

        p.Dispose();
        p = null;
        merging = stopping = false;
        count++;
        if (ending)
            Join();
        else if (!paused)
            Begin(region);
        else
            Display();
    }
    [DllImport("user32.dll")]
    static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    public static void Run()
    {
        try
        {
            if (!SetProcessDpiAwarenessContext(new IntPtr(-4)))
                SetProcessDPIAware();
        }
        catch (EntryPointNotFoundException)
        {
            SetProcessDPIAware();
        }
        Application.EnableVisualStyles();
        Application.Run(new Recorder());
    }
}
