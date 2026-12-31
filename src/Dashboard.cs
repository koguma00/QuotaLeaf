using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using D = System.Collections.Generic.Dictionary<string, object>;

partial class Leaf : Form
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr h);
    [DllImport("kernel32.dll")]
    static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [StructLayout(LayoutKind.Sequential)]
    class Mem
    {
        public uint size = 64, load;
        public ulong total, free, a, b, c, d, e;
    }
    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx([In, Out] Mem m);
    long idle, kernel, user;
    int cpu, ram;
    List<int> cpus = new List<int>(), rams = new List<int>();
    Record data = new Record();
    int files, errors, hover = -1;
    bool compact, busy, ready, alerts, preview;
    float scale;
    Point grab;
    bool moving;
    HashSet<string> sent = new HashSet<string>();
    ContextMenuStrip menu = new ContextMenuStrip();
    NotifyIcon tray = new NotifyIcon();
    System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer();
    DateTime next;
    static Color C(string s)
    {
        return ColorTranslator.FromHtml("#" + s);
    }
    string bg = "EDEDED", panel = "FFFFFF", white = "192638", muted = "495B72", green = "007565",
           blue = "275C92", dim = "D6DFE3", amber = "914200", bars = "87A9AF";
    void MatchTheme(Color color, bool light)
    {
        string next =
            light ? color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2") : "10171D";
        if (next == bg)
            return;
        bg = next;
        panel = light ? "FFFFFF" : "1A252D";
        white = light ? "192638" : "F0F5F6";
        muted = light ? "495B72" : "9FB2BE";
        green = light ? "007565" : "60E6BA";
        blue = light ? "275C92" : "8EBBFF";
        dim = light ? "D6DFE3" : "31404B";
        amber = light ? "914200" : "FFCB79";
        bars = light ? "87A9AF" : "477886";
        BackColor = C(bg);
        Invalidate();
    }
    Graphics g;
    void TextAt(string s, float x, float y, float size, string color, bool bold = false, bool right = false)
    {
        using (var font = new Font(I18n.FontName, size, bold ? FontStyle.Bold : FontStyle.Regular,
                                   GraphicsUnit.Pixel)) using (var brush = new SolidBrush(C(color)))
        {
            if (right)
                x -= g.MeasureString(s, font).Width;
            g.DrawString(s, font, brush, x, y);
        }
    }
    void Box(float x, float y, float w, float h, string c, float radius = 8)
    {
        if (w <= 0 || h <= 0)
            return;
        float a = Math.Min(Math.Min(w, h), radius * 2);
        using (var b = new SolidBrush(C(c))) using (var path = new GraphicsPath())
        {
            path.AddArc(x, y, a, a, 180, 90);
            path.AddArc(x + w - a, y, a, a, 270, 90);
            path.AddArc(x + w - a, y + h - a, a, a, 0, 90);
            path.AddArc(x, y + h - a, a, a, 90, 90);
            path.CloseFigure();
            g.FillPath(b, path);
        }
    }
    static string F(long v)
    {
        return v >= 1000000000 ? (v / 1e9).ToString("0.00") + "B"
               : v >= 1000000  ? (v / 1e6).ToString("0.00") + "M"
               : v >= 1000     ? (v / 1e3).ToString("0.#") + "K"
                               : v.ToString();
    }
    static string DayKey(DateTime t)
    {
        return t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
    bool LocalDay(DateTime t)
    {
        return Online && !server.Days.ContainsKey(DayKey(t)) && data.Days.ContainsKey(DayKey(t));
    }
    long Day(DateTime t)
    {
        long value;
        if (Online && server.Days.TryGetValue(DayKey(t), out value))
            return value;
        return data.Days.TryGetValue(DayKey(t), out value) ? value : 0;
    }
    string DayLabel(DateTime t)
    {
        if (Online && !server.Days.ContainsKey(DayKey(t)) && !LocalDay(t))
            return I18n.T("기록 대기", "Pending");
        return (LocalDay(t) ? I18n.T("로컬  ", "Local  ") : "") + Day(t).ToString("N0");
    }
    string Label(Limit l)
    {
        return l.Minutes == 10080    ? I18n.T("주간", "Weekly")
               : l.Minutes % 60 == 0 ? l.Minutes / 60 + I18n.T("시간", "h")
                                     : l.Minutes + I18n.T("분", "m");
    }
    string Pct(Limit l)
    {
        return l == null || l.When <= DateTime.Now ? "—" : l.Left.ToString("0.#") + "%";
    }
    Limit MainLimit()
    {
        return Limits.OrderByDescending(x => x.Minutes).FirstOrDefault();
    }
    string Until(Limit l)
    {
        var t = l.When - DateTime.Now;
        if (t.TotalSeconds <= 0)
            return I18n.T("새 기록 대기 중", "Waiting for usage");
        return (t.Days > 0 ? t.Days + I18n.T("일 ", "d ") : "") + t.Hours + I18n.T("시간 ", "h ") +
               t.Minutes + I18n.T("분 후", "m left");
    }
    void Spark(List<int> points, int x, int y, string color)
    {
        using (var pen = new Pen(C(color), 2))
        {
            for (int i = 1; i < points.Count; i++)
                if (points[i] >= 0 && points[i - 1] >= 0)
                    g.DrawLine(pen, x + 1.75f * (i - 1), y - points[i - 1] * .28f, x + i * 1.75f,
                               y - points[i] * .28f);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        g = e.Graphics;
        g.ScaleTransform(scale, scale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.Clear(C(bg));
        var l = MainLimit();
        var today = DateTime.Today;
        string credit = l == null ? null : l.Credits(false);
        if (compact)
        {
            Box(12, 13, 6, 28, green);
            TextAt(credit != null ? I18n.T("크레딧", "Credits")
                   : l == null    ? I18n.T("한도", "Quota")
                                  : Label(l),
                   24, 6, 12, muted);
            TextAt(credit != null ? l.Credits(true) : Pct(l), 22, 22, credit != null ? 12 : 18, green, true);
            string[] shortLabels = { "CPU", "GPU", "RAM" }, shortValues = { cpu + "%", GpuText, ram + "%" };
            for (int i = 0; i < 3; i++)
            {
                TextAt(shortLabels[i], 76 + 45 * i, 7, 11, muted, true);
                TextAt(shortValues[i], 76 + 45 * i, 24, 13, white, true);
            }
            TextAt("↗", 213, 12, 19, white);
            return;
        }
        Box(21, 19, 8, 23, green);
        TextAt("Quota Leaf", 36, 13, 21, white, true);
        Box(173, 12, 150, 34, dim);
        TextAt(weeklyView ? I18n.T("‹   대시보드", "‹   Dashboard")
                          : I18n.T("채팅별 주간 사용  ›", "Weekly chats  ›"),
               187, 19, 13, green, true);
        TextAt("···", 352, 10, 21, white, true);
        TextAt("▣", 400, 16, 16, muted);
        TextAt("×", 443, 10, 23, muted);
        if (weeklyView)
        {
            DrawChats();
            return;
        }
        Box(18, 61, 444, 154, panel, 15);
        if (l == null)
            TextAt(ready && files == 0 ? I18n.T("Codex 세션 기록 없음", "No Codex sessions found")
                   : ready             ? I18n.T("표시할 한도 기록이 없습니다", "No quota snapshot available")
                                       : I18n.T("로컬 세션을 집계하고 있습니다…", "Reading local sessions…"),
                   35, 114, 17, white, true);
        else
        {
            TextAt(credit != null ? I18n.T("남은 크레딧", "Credits remaining")
                                  : Label(l) + I18n.T(" 잔여량", " remaining"),
                   34, 76, 15, white, true);
            TextAt((Online ? "CONNECTED   ·   " : "") + (Online ? server.Plan : data.Plan).ToUpperInvariant(),
                   443, 78, 12, green, true, true);
            if (credit != null)
                TextAt(credit, 30, 100, credit.Length > 10 ? 25 : 34, green, true);
            else
                TextAt(Pct(l), 30, 96, 41, l.Left <= 20 ? amber : green, true);
            TextAt(Until(l), 444, 105, 15, white, true, true);
            TextAt(l.When.ToString("MM/dd  HH:mm") + I18n.T(" 초기화", " reset"), 444, 130, 13, muted, false,
                   true);
            if (credit != null)
                Box(36, 164, 408, 1, dim);
            else
                Box(36, 161, 408, 9, dim);
            if (l.When > DateTime.Now)
                Box(36, 161, (float)(4.08 * l.Left), 9, l.Left <= 20 ? amber : green);
            var other = Limits.FirstOrDefault(a => a != l);
            if (credit != null)
                TextAt(Label(l) + I18n.T(" 잔여 0%", " left 0%") +
                           (other == null ? "" : "   ·   " + Label(other) + "  " + Pct(other)),
                       34, 180, 13, muted);
            else
                TextAt(other == null
                           ? I18n.T("사용량  ", "Used  ") +
                                 (l.When > DateTime.Now ? (100 - l.Left).ToString("0.#") + "%" : "—") +
                                 "   ·   " + l.Minutes / 60 + I18n.T("시간 기준", "h window")
                           : Label(other) + I18n.T(" 잔여  ", " left  ") + Pct(other) + "   ·   " +
                                 other.When.ToString("MM/dd HH:mm") + I18n.T(" 초기화", " reset"),
                       34, 180, 13, muted);
        }
        TextAt(I18n.T("일별 토큰", "Daily tokens"), 19, 233, 17, white, true);
        var chosen = today.AddDays(hover < 0 ? 0 : hover - 13);
        TextAt((hover < 0 ? I18n.T("오늘", "Today") : chosen.ToString("MM/dd")) + "   " + DayLabel(chosen),
               460, 234, 15, LocalDay(chosen) ? blue : green, true, true);
        long peak = Enumerable.Range(0, 14).Max(i => Day(today.AddDays(-i)));
        Box(23, 358, 434, 1, dim);
        for (int i = 0; i < 14; i++)
        {
            var t = today.AddDays(i - 13);
            long v = Day(t);
            float h = peak == 0 ? 0 : Math.Max(v > 0 ? 3 : 0, 83f * v / peak);
            Box(25 + i * 31, 358 - h, 23, h,
                LocalDay(t)                     ? blue
                : i == (hover < 0 ? 13 : hover) ? green
                                                : bars,
                4);
            if (i % 3 == 0 && i != 12 || i == 13)
                TextAt(t.ToString("MM/dd"), 19 + i * 31, 364, 11, muted);
        }
        int streak = 0, best = 0, run = 0;
        DateTime prev = DateTime.MinValue;
        foreach (var d in data.Days.Keys.OrderBy(a => a))
        {
            DateTime dt;
            if (!DateTime.TryParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None,
                                        out dt))
                continue;
            run = (dt - prev).Days == 1 ? run + 1 : 1;
            best = Math.Max(run, best);
            prev = dt;
        }
        while (data.Days.ContainsKey(DayKey(today.AddDays(-streak))))
            streak++;
        var span = Online && server.Longest.HasValue ? TimeSpan.FromSeconds(server.Longest.Value)
                                                     : TimeSpan.FromMilliseconds(data.Longest);
        long life = Online && server.Lifetime.HasValue ? server.Lifetime.Value : data.Days.Values.Sum();
        long peakDay =
            Online && server.Peak.HasValue ? server.Peak.Value : data.Days.Values.DefaultIfEmpty().Max();
        if (Online)
        {
            streak = (int)(server.Streak ?? streak);
            best = (int)(server.Best ?? best);
        }
        string[] labels = { I18n.T("누적 토큰", "Total tokens"), I18n.T("하루 최대", "Daily peak"),
                            I18n.T("연속 / 최장", "Streak / best"), I18n.T("최장 턴", "Longest turn") };
        string[] values = { F(life), F(peakDay), streak + " / " + best + I18n.T("일", "d"),
                            (int)span.TotalHours + "h " + span.Minutes + "m" };
        for (int i = 0; i < 4; i++)
        {
            TextAt(labels[i], 20 + i * 112, 399, 12, muted);
            TextAt(values[i], 19 + i * 112, 418, 17, white, true);
        }
        string[] metrics = { "CPU", "GPU", "RAM" }, percent = { cpu + "%", GpuText, ram + "%" },
                 colors = { green, blue, green };
        var history = new[] { cpus, gpus, rams };
        for (int i = 0; i < 3; i++)
        {
            int x = 18 + 150 * i;
            Box(x, 464, 144, 68, panel, 12);
            TextAt(metrics[i], x + 10, 474, 12, muted, true);
            TextAt(percent[i], x + 9, 492, 19, colors[i], true);
            Spark(history[i], x + 73, 511, colors[i]);
        }
        TextAt(SourceLabel(), 19, 544, 13, Online ? green : connected ? amber : muted, true);
        DateTime last;
        bool has = DateTime.TryParse(data.Stamp, out last);
        string info =
            Online
                ? (server.Full ? I18n.T("계정 통계", "Account") : I18n.T("일부 로컬 통계", "Mixed stats")) +
                      (server.Days.Count == 0 ? ""
                                              : I18n.T("  ·  일별 집계 ", "  ·  through ") +
                                                    server.Days.Keys.OrderBy(d => d).Last().Substring(5)) +
                      (Enumerable.Range(0, 14).Any(i => LocalDay(today.AddDays(-i)))
                           ? I18n.T("  ·  파랑은 로컬", "  ·  blue = local")
                           : "")
            : has ? I18n.T("로컬 한도 기록  ", "Local snapshot  ") +
                        last.ToLocalTime().ToString("MM/dd HH:mm:ss")
                  : I18n.T("한도 기록 없음", "No quota snapshot");
        TextAt(info + (errors > 0 ? I18n.T("  ·  오류 ", "  ·  Errors ") + errors : ""), 19, 570, 12,
               errors > 0 ? amber : muted);
        Box(363, 550, 98, 38, dim);
        TextAt(busy || syncing ? I18n.T("집계 중", "Loading") : I18n.T("새로고침", "Refresh"), 380, 558, 14,
               white, true);
    }
    void Sample()
    {
        long i, k, u;
        if (GetSystemTimes(out i, out k, out u))
        {
            long t = k - kernel + u - user;
            if (kernel > 0 && t > 0)
                cpu = (int)Math.Max(0, Math.Min(100, 100 - 100 * (i - idle) / t));
            kernel = k;
            user = u;
            idle = i;
        }
        var m = new Mem();
        if (GlobalMemoryStatusEx(m))
            ram = (int)m.load;
        gpu = Nvidia.Read();
        if (gpu < 0)
            gpu = EngineMeter.Read();
        gpus.Add(gpu);
        if (gpus.Count > 36)
            gpus.RemoveAt(0);
        cpus.Add(cpu);
        rams.Add(ram);
        if (cpus.Count > 36)
        {
            cpus.RemoveAt(0);
            rams.RemoveAt(0);
        }
    }
    void RefreshData(bool force = false)
    {
        SyncAccount(force);
        if (busy)
            return;
        busy = true;
        next = DateTime.Now.AddSeconds(30);
        ThreadPool.QueueUserWorkItem(delegate {
            int n = 0, err = 0;
            Record result = null;
            try
            {
                result = Scan.Run(out n, out err);
            }
            catch
            {
                err++;
            }
            if (IsDisposed || !IsHandleCreated)
                return;
            try
            {
                BeginInvoke((Action)delegate {
                    if (result != null)
                    {
                        data = result;
                        files = n;
                    }
                    errors = err;
                    ready = true;
                    busy = false;
                    IconUpdate();
                    Invalidate();
                    CheckAlert();
                });
            }
            catch (InvalidOperationException)
            {
            }
        });
    }
    void CheckAlert()
    {
        if (!alerts)
            return;
        DateTime updated;
        if (!Online && (!DateTime.TryParse(data.Stamp, out updated) ||
                        (DateTime.Now - updated.ToLocalTime()).TotalMinutes > 15))
            return;
        foreach (var l in Limits)
        {
            var delta = (l.When - DateTime.Now).TotalMinutes;
            if (delta <= 0)
                continue;
            string tag = delta <= 60 ? "hour" : l.Left <= 10 ? "10" : l.Left <= 20 ? "20" : null;
            if (tag != null && sent.Add(l.Minutes + "-" + l.Reset + "-" + tag))
                tray.ShowBalloonTip(5000, "Quota Leaf",
                                    Label(l) + I18n.T(" 잔여 ", " left ") + Pct(l) + " · " + Until(l) +
                                        I18n.T(" 초기화", " reset"),
                                    ToolTipIcon.Info);
        }
    }
    string iconText = "";
    void IconUpdate()
    {
        var l = MainLimit();
        string s = l == null || l.When <= DateTime.Now ? "Q" : Math.Floor(l.Left).ToString();
        string tooltip = "Quota Leaf  ·  " + (Online ? "Connected  ·  " : "Local  ·  ") +
                         (l == null ? I18n.T("로컬 기록 대기", "Waiting for data")
                                    : Label(l) + " " + Pct(l) + "  |  " + l.When.ToString("MM/dd HH:mm") +
                                          I18n.T(" 초기화", " reset"));
        if (l != null && l.Credits(false) != null)
            tooltip = "Quota Leaf  ·  " + I18n.T("크레딧 ", "Credits ") + l.Credits(false) + "  |  " +
                      Label(l) + " 0%  ·  " + l.When.ToString("MM/dd HH:mm");
        tray.Text = tooltip.Substring(0, Math.Min(63, tooltip.Length));
        if (s == iconText)
            return;
        iconText = s;
        using (var bmp = new Bitmap(32, 32)) using (var a = Graphics.FromImage(bmp)) using (
            var font = new Font("Segoe UI", s.Length > 2 ? 15 : 21, FontStyle.Bold, GraphicsUnit.Pixel))
        {
            a.Clear(C(l != null && l.Left <= 20 ? "FFCB79" : "60E6BA"));
            a.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            a.DrawString(s, font, Brushes.Black, new RectangleF(0, 0, 32, 32),
                         new StringFormat() { Alignment = StringAlignment.Center,
                                              LineAlignment = StringAlignment.Center });
            var h = bmp.GetHicon();
            var old = tray.Icon;
            using (var ic = Icon.FromHandle(h))
            {
                tray.Icon = (Icon)ic.Clone();
            }
            DestroyIcon(h);
            if (old != null)
                old.Dispose();
        }
    }
    void Place(bool mini, Screen target = null)
    {
        compact = mini;
        TopMost = mini;
        var area = (target ?? Screen.FromPoint(Cursor.Position)).WorkingArea;
        scale = Math.Min(scale, Math.Min((area.Height - 20) / 606f, (area.Width - 20) / 480f));
        ClientSize = new Size((int)((mini ? 246 : 480) * scale), (int)((mini ? 54 : 606) * scale));
        Location = new Point(area.Right - Width - 10, area.Bottom - Height - 10);
        Invalidate();
    }
    void Open(bool mini, Screen target = null)
    {
        Place(mini, target);
        Show();
        Activate();
        RefreshData();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;
        int x = (int)(e.X / scale), y = (int)(e.Y / scale);
        if (compact && x > 205)
        {
            Open(false);
            return;
        }
        if (!compact && y < 55 && x >= 338)
        {
            if (x >= 432)
                Hide();
            else if (x >= 389)
                Open(true);
            else
                menu.Show(this, e.Location);
            return;
        }
        if (!compact && !weeklyView && x >= 360 && y >= 545)
        {
            RefreshData(true);
            return;
        }
        if (!compact && y < 55 && x >= 173 && x < 324)
        {
            weeklyView = !weeklyView;
            selectedId = null;
            modelIndex = 0;
            Invalidate();
            return;
        }
        if (!compact && weeklyView && y >= 55)
        {
            ChatClick(x, y);
            return;
        }
        if (compact || y < 55)
        {
            moving = true;
            grab = e.Location;
            Capture = true;
        }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        moving = false;
        Capture = false;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (moving)
        {
            Location = new Point(Cursor.Position.X - grab.X, Cursor.Position.Y - grab.Y);
            return;
        }
        int x = (int)(e.X / scale), y = (int)(e.Y / scale);
        int h = !compact && x >= 21 && x < 455 && y >= 264 && y <= 380 ? (x - 21) / 31 : -1;
        if (h != hover)
        {
            hover = h;
            Invalidate();
        }
        Cursor = weeklyView || compact || y < 55 && x >= 173 || y < 55 && x >= 338 || x >= 360 && y >= 545 ||
                         h >= 0
                     ? Cursors.Hand
                     : Cursors.Default;
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        hover = -1;
        Invalidate();
    }
    public Leaf(bool shot, bool hidden)
    {
        preview = shot;
        if (!preview)
            Prefs.Load();
        Text = "Quota Leaf";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        BackColor = C(bg);
        StartPosition = FormStartPosition.Manual;
        using (var a = CreateGraphics()) scale = shot ? 1 : a.DpiX / 96f;
        Place(false);
        BuildMenu();
        tray.ContextMenuStrip = menu;
        tray.MouseClick += delegate(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (Visible)
                    Hide();
                else
                    Open(compact);
            }
        };
        KeyPreview = true;
        KeyDown += delegate(object o, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
                Hide();
            if (e.KeyCode == Keys.F5)
                RefreshData(true);
        };
        FormClosed += delegate
        {
            tick.Stop();
            if (request != null)
                request.Cancel();
            foreach (var bar in docks.Values)
                bar.Dispose();
            Nvidia.Free();
            EngineMeter.Free();
            tray.Visible = false;
            tray.Dispose();
        };
        if (preview)
            return;
        IconUpdate();
        tray.Visible = true;
        Sample();

        Shown += delegate
        {
            if (hidden)
                Hide();
            SyncBars();
            RefreshData();
            tick.Start();
        };
        tick.Interval = 2000;
        tick.Tick += delegate
        {
            Sample();
            SyncBars();
            SyncAccount(false);
            if (DateTime.Now >= next)
                RefreshData();
            if (Visible)
                Invalidate();
        };
    }
    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        bool first;
        using (var mutex = new Mutex(true, @"Local\QuotaLeafDesktop1", out first))
        {
            if (first)
                Application.Run(new Leaf(false, args.Contains("--tray")));
            else
            {
                Prefs.Load();
                MessageBox.Show(I18n.T("이미 실행 중입니다. 작업 표시줄의 숫자 아이콘을 클릭하세요.",
                                       "Already running. Check the tray icon or taskbar."),
                                "Quota Leaf");
            }
        }
    }
}
