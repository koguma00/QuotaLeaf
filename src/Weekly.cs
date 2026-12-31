using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Leaf
{
    bool weeklyView;
    int firstRow, modelIndex;
    string selectedId;
    readonly Dictionary<IntPtr, DockBar> docks = new Dictionary<IntPtr, DockBar>();
    void SyncBars()
    {
        var live =
            DockBar.Taskbars().Where(h => Prefs.Current.Display(Screen.FromHandle(h).DeviceName)).ToList();
        foreach (var key in docks.Keys.Where(k => !live.Contains(k)).ToArray())
        {
            docks[key].Dispose();
            docks.Remove(key);
        }
        foreach (var key in live)
        {
            DockBar bar;
            if (!docks.TryGetValue(key, out bar))
                docks[key] = bar = new DockBar(this);
            bar.Sync(key);
        }
    }
    int gpu = -1;
    string GpuText
    {
        get {
            return gpu < 0 ? "—" : gpu + "%";
        }
    }
    List<int> gpus = new List<int>();
    static class Nvidia
    {
        const string lib = "nvml.dll";
        [DllImport(lib, CallingConvention = CallingConvention.Cdecl),
         DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlInit_v2();
        [DllImport(lib, CallingConvention = CallingConvention.Cdecl),
         DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport(lib, CallingConvention = CallingConvention.Cdecl),
         DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out Rates rates);
        [DllImport(lib, CallingConvention = CallingConvention.Cdecl),
         DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlShutdown();
        [StructLayout(LayoutKind.Sequential)]
        struct Rates
        {
            public uint Core, Memory;
        }
        static IntPtr device;
        static bool initialized;
        static DateTime retry;
        public static int Read()
        {
            if (DateTime.UtcNow < retry)
                return -1;
            try
            {
                if (!initialized)
                    initialized = nvmlInit_v2() == 0;
                if (initialized &&
                    (device != IntPtr.Zero || nvmlDeviceGetHandleByIndex_v2(0, out device) == 0))
                {
                    Rates value;
                    if (nvmlDeviceGetUtilizationRates(device, out value) == 0 && value.Core <= 100)
                        return (int)value.Core;
                }
            }
            catch
            {
            }
            device = IntPtr.Zero;
            retry = DateTime.UtcNow.AddMinutes(1);
            return -1;
        }
        public static void Free()
        {
            if (initialized)
            {
                nvmlShutdown();
                initialized = false;
            }
        }
    }
    void ClipText(string text, int x, int y, int width, int size, string color, bool bold)
    {
        using (var f =
                   new Font(I18n.FontName, size, bold ? FontStyle.Bold : FontStyle.Regular,
                            GraphicsUnit.Pixel)) using (var b =
                                                            new SolidBrush(
                                                                C(color))) using (var sf = new StringFormat {
            Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap
        }) g.DrawString(text, f, b, new RectangleF(x, y, width, 26), sf);
    }
    static string Alias(Chat c)
    {
        return I18n.T("채팅 ", "Chat ") + c.Id.Substring(Math.Max(0, c.Id.Length - 6));
    }
    internal static string ChatLabel(Chat c)
    {
        return Prefs.Current.Titles && !String.IsNullOrWhiteSpace(c.Name) ? c.Name : Alias(c);
    }
    internal static string ChatSubtitle(Chat c)
    {
        return Prefs.Current.Titles && !String.IsNullOrWhiteSpace(c.Project)
                   ? c.Project
                   : String.Join(", ", c.Models.Keys);
    }
    static string ShareLabel(double? share)
    {
        return share.HasValue ? share.Value.ToString("0.00") + "%p" : "—";
    }
    static string ExtraLabel(decimal? amount)
    {
        return !amount.HasValue                            ? "—"
               : amount.Value > 0 && amount.Value < 0.005m ? "<0.01"
                                                           : amount.Value.ToString("N2");
    }
    void DrawSplit(List<Chat> chats, Chat chosen, Limit w)
    {
        WeekSplit split = data.Split;
        var net = split.Net(w);
        string cut =
            split.Cut == 0
                ? I18n.T("전환 시각 확인 중", "Waiting for a local snapshot")
                : DateTimeOffset.FromUnixTimeMilliseconds(split.Cut).LocalDateTime.ToString("MM/dd HH:mm");
        TextAt(chosen == null ? I18n.T("주간 한도와 추가 사용", "Quota and credits")
                              : I18n.T("채팅별 계산 내역", "Chat breakdown"),
               18, 65, 19, white, true);
        TextAt(I18n.T("순감소  ", "Net drop  ") + ExtraLabel(net), 460, 69, 15, blue, true, true);
        TextAt(split.Cut == 0 ? cut
                              : I18n.T("한도 소진  ", "Exhausted  ") + cut + "   ·   " +
                                    w.When.ToString("MM/dd HH:mm") + I18n.T(" 초기화", " reset"),
               19, 101, 13, muted);
        if (chosen == null)
        {
            firstRow = Math.Min(firstRow, Math.Max(0, chats.Count - 7));
            TextAt(I18n.T("채팅", "Chat"), 19, 135, 12, muted, true);
            TextAt(I18n.T("주간 한도", "Quota"), 342, 135, 12, muted, true, true);
            TextAt(I18n.T("추가 크레딧", "Extra credits"), 460, 135, 12, muted, true, true);
            for (int i = 0; i < 7 && firstRow + i < chats.Count; i++)
            {
                Chat c = chats[firstRow + i];
                int y = 160 + i * 46;
                Box(18, y, 444, 42, panel, 6);
                ClipText(ChatLabel(c), 26, y + 1, 230, 14, white, true);
                ClipText(ChatSubtitle(c), 26, y + 21, 230, 11, muted, false);
                var share = split.Share(c);
                var extra = split.Extra(c, w);
                TextAt(ShareLabel(share), 342, y + 10, 14, share == 0 ? muted : green, true, true);
                string amount = ExtraLabel(extra);
                TextAt(amount, 456, y + 10, amount.Length > 10 ? 12 : 14, extra == 0 ? muted : blue, true,
                       true);
                if (extra > 0 && net > 0)
                    Box(357, y + 34, (float)(95m * extra.Value / net.Value), 2, blue);
            }
            TextAt(I18n.T("행 선택으로 상세 보기", "Select a chat for details"), 18, 489, 12, muted);
            if (chats.Count > 7)
                TextAt("◀     " + (firstRow + 1) + "–" + Math.Min(firstRow + 7, chats.Count) + " / " +
                           chats.Count + "     ▶",
                       460, 487, 14, white, true, true);
        }
        else
        {
            Box(18, 138, 444, 117, panel, 10);
            ClipText(ChatLabel(chosen), 28, 143, 424, 15, white, true);
            ClipText(ChatSubtitle(chosen), 28, 165, 424, 11, muted, false);
            TextAt(I18n.T("주간 한도", "Weekly share"), 28, 190, 12, muted);
            TextAt(I18n.T("추가 크레딧 추정", "Est. extra credits"), 238, 190, 12, muted);
            TextAt(ShareLabel(split.Share(chosen)), 28, 207, 21, green, true);
            TextAt(ExtraLabel(split.Extra(chosen, w)), 238, 207, 21, blue, true);
            TextAt(I18n.T("표준 단가 환산", "Standard rates"), 19, 270, 12, muted);
            TextAt(I18n.T("이 채팅", "This chat"), 298, 270, 12, muted, false, true);
            TextAt(I18n.T("전체 채팅", "All chats"), 454, 270, 12, muted, false, true);
            for (int i = 0; i < 2; i++)
            {
                bool before = i == 0;
                int y = 296 + i * 30;
                bool ok = split.Cut > 0 &&
                          (before ? !split.UnknownBefore && split.HasHistory : !split.UnknownAfter);
                TextAt(before ? I18n.T("소진 시점까지", "Through cutoff")
                              : I18n.T("소진 이후", "After cutoff"),
                       19, y, 14, white);
                TextAt(ok ? (before ? chosen.Included : chosen.ExtraWeight).ToString("N2") : "—", 298, y, 14,
                       white, true, true);
                TextAt(ok ? (before ? split.Before : split.After).ToString("N2") : "—", 454, y, 14, white,
                       true, true);
            }
            Box(20, 358, 439, 1, dim);
            TextAt(I18n.T("전환 잔액", "Opening balance"), 19, 370, 13, muted);
            TextAt(ExtraLabel(split.Opening), 204, 370, 14, white, true, true);
            TextAt(I18n.T("현재 잔액", "Latest balance"), 245, 370, 13, muted);
            TextAt(ExtraLabel(w.Left == 0 && !w.Unlimited ? w.Balance : null), 455, 370, 14, white, true,
                   true);
            TextAt(I18n.T("추가 크레딧 = 잔액 순감소 × 소진 이후 이 채팅의 비용 비중",
                          "Extra = net balance drop × share of costs after cutoff"),
                   19, 409, 13, muted);
            Box(18, 460, 124, 39, dim);
            TextAt(I18n.T("‹  채팅 목록", "‹  All chats"), 34, 468, 14, white, true);
            Box(258, 460, 204, 39, dim);
            TextAt(I18n.T("전체 주간 토큰 상세  ›", "Full week tokens  ›"), 281, 468, 14, white, true);
        }
        Box(18, 519, 444, 1, dim);
        string note = split.UnknownBefore || split.UnknownAfter
                          ? I18n.T("단가 미지원 구간은 추정치를 표시하지 않습니다.",
                                   "Unknown rates prevent some estimates.")
                      : !net.HasValue ? I18n.T("전환·현재 잔액을 비교할 수 없어 추가분 계산을 보류합니다.",
                                               "Balance comparison unavailable.")
                      : !split.HasHistory ? I18n.T("소진 전 기록이 없어 주간 비율을 표시하지 않습니다.",
                                                   "Pre-cutoff history unavailable.")
                      : split.After <= 0 && net > 0
                          ? I18n.T("소진 이후 기록이 없어 차감액을 배분할 수 없습니다.",
                                   "No local cost data after cutoff.")
                          : I18n.T("주간 비율은 소진 시점에 고정 · 추가분은 이후 비용으로 배분",
                                   "Quota frozen at cutoff. Extra credits are estimated.");
        TextAt(note, 18, 530, 12, amber);
        TextAt(I18n.T("충전·환불·다른 기기 사용 시 실제 차감과 다를 수 있습니다.",
                      "Top-ups, refunds and other devices affect the estimate."),
               18, 552, 12, muted);
        TextAt(connected ? SourceLabel() : I18n.T("로컬 기록", "Local history"), 18, 575, 12, muted);
        TextAt(I18n.T("새로고침", "Refresh"), 460, 574, 13, green, true, true);
    }
    bool fullWeek;
    void DrawChats()
    {
        var w = Limits.FirstOrDefault(l => l.Minutes == 10080);
        var chats = VisibleChats;
        var chosen = chats.FirstOrDefault(c => c.Id == selectedId);
        if (w == null || w.When <= DateTime.Now || chats.Count == 0)
        {
            TextAt(
                Online && ready ? I18n.T("이번 주 로컬 채팅 기록 대기 중", "Waiting for matching local chats")
                : ready
                    ? I18n.T("새 주간 한도 기록을 기다리고 있습니다", "Waiting for a weekly usage snapshot")
                    : I18n.T("세션 기록을 읽고 있습니다…", "Reading sessions…"),
                22, 115, 16, white, true);
            TextAt(SourceLabel(), 22, 155, 13, muted);
            TextAt(I18n.T("새로고침", "Refresh"), 460, 574, 13, green, true, true);
            return;
        }
        bool spent = data.Split.Cut > 0 || w.Left == 0;
        if (spent && (chosen == null || !fullWeek))
        {
            DrawSplit(chats, chosen, w);
            return;
        }
        double total = chats.Sum(c => c.Cost);
        bool valid = total > 0 && !chats.Any(c => c.Unknown);
        TextAt(chosen == null ? I18n.T("채팅별 주간 소진 추정", "Weekly estimates")
                              : I18n.T("채팅별 계산 내역", "Chat breakdown"),
               18, 65, 20, white, true);
        TextAt(I18n.T("계정 사용  ", "Used  ") + (100 - w.Left).ToString("0.#") + "%", 460, 69, 15, green,
               true, true);
        TextAt(w.When.AddDays(-7).ToString("MM/dd HH:mm") + "  –  " + w.When.ToString("MM/dd HH:mm") +
                   "    ·    " + chats.Count + I18n.T("개 채팅", " chats"),
               19, 101, 13, muted);
        if (chosen == null)
        {
            firstRow = Math.Min(firstRow, Math.Max(0, chats.Count - 7));
            TextAt(Prefs.Current.Titles ? I18n.T("채팅 / 프로젝트", "Chat / project")
                                        : I18n.T("채팅 / 모델", "Chat / model"),
                   19, 135, 12, muted, true);
            TextAt(I18n.T("표준 크레딧", "Credits"), 360, 135, 12, muted, true, true);
            TextAt(I18n.T("한도 추정", "Est. share"), 460, 135, 12, muted, true, true);
            for (int i = 0; i < 7 && i + firstRow < chats.Count; i++)
            {
                var c = chats[i + firstRow];
                int y = 160 + i * 46;
                Box(18, y, 444, 42, panel, 6);
                ClipText(ChatLabel(c), 26, y + 1, 260, 14, white, true);
                ClipText(ChatSubtitle(c), 26, y + 21, 260, 11, muted, false);
                TextAt(c.Unknown ? I18n.T("미지원", "N/A") : c.Cost.ToString("N1"), 360, y + 10, 14, blue,
                       true, true);
                TextAt(valid ? ((100 - w.Left) * c.Cost / total).ToString("0.00") + "%p" : "—", 456, y + 9,
                       15, green, true, true);
                if (valid)
                    Box(375, y + 34, (float)(75 * c.Cost / Math.Max(0.001, chats[0].Cost)), 2, green);
            }
            TextAt(I18n.T("행 선택으로 상세 보기", "Select a chat for details"), 18, 489, 12, muted);
            if (chats.Count > 7)
                TextAt("◀     " + (firstRow + 1) + "–" + Math.Min(chats.Count, firstRow + 7) + " / " +
                           chats.Count + "     ▶",
                       460, 487, 14, white, true, true);
        }
        else
        {
            Box(18, 138, 444, 76, panel);
            ClipText(ChatLabel(chosen), 28, 139, 424, 15, white, true);
            ClipText(ChatSubtitle(chosen), 28, 160, 424, 11, muted, false);
            if (spent)
                TextAt(ShareLabel(data.Split.Share(chosen)), 28, 174, 22, green, true);
            else
                TextAt(valid ? ((100 - w.Left) * chosen.Cost / total).ToString("0.00") + "%p" : "—", 28,
                       174, 22, green, true);
            TextAt(chosen.Unknown ? I18n.T("단가 미지원", "Rate unavailable")
                                  : chosen.Cost.ToString("N2") + " / " + total.ToString("N2") +
                                        I18n.T(" 크레딧", " credits"),
                   451, 178, 14, blue, true, true);
            var row = chosen.Models.ElementAt(modelIndex % chosen.Models.Count);
            double[] price;
            bool known = Chat.Rates.TryGetValue(row.Key, out price);
            ClipText(row.Key, 19, 232, 300, 16, white, true);
            if (chosen.Models.Count > 1)
                TextAt(I18n.T("다음 모델  ▶", "Next model  ▶"), 460, 233, 13, green, true, true);
            string[] names = { I18n.T("일반 입력", "Input"), I18n.T("캐시 입력", "Cached"),
                               I18n.T("출력", "Output") };
            long[] nums = { row.Value.Input, row.Value.Cached, row.Value.Output };
            TextAt(I18n.T("구분", "Type"), 20, 272, 12, muted);
            TextAt(I18n.T("토큰", "Tokens"), 230, 272, 12, muted, false, true);
            TextAt(I18n.T("단가 / 1M", "Rate / 1M"), 341, 272, 12, muted, false, true);
            TextAt(I18n.T("크레딧", "Credits"), 460, 272, 12, muted, false, true);
            for (int i = 0; i < 3; i++)
            {
                int y = 304 + i * 37;
                TextAt(names[i], 19, y, 14, white);
                TextAt(nums[i].ToString("N0"), 230, y, 15, white, true, true);
                TextAt(known ? price[i].ToString() : "—", 341, y, 14, muted, false, true);
                TextAt(known ? (nums[i] * price[i] / 1e6).ToString("N2") : "—", 460, y, 14, blue, true, true);
            }
            if (spent)
                TextAt(I18n.T("한도 고정 · 아래 비용은 주간 전체 표준 단가 기준",
                              "Fixed share · costs use full-week tokens"),
                       19, 420, 14, white);
            else
                TextAt(I18n.T("계정 사용률 × 이 채팅 크레딧 ÷ 로컬 전체 크레딧",
                              "Account usage × chat credits ÷ all local credits"),
                       19, 420, 14, white);
            Box(18, 460, 124, 39, dim);
            if (spent)
                TextAt(I18n.T("‹  계산 내역", "‹  Breakdown"), 30, 468, 14, white, true);
            else
                TextAt(I18n.T("‹  채팅 목록", "‹  All chats"), 34, 468, 14, white, true);
        }
        Box(18, 519, 444, 1, dim);
        TextAt(valid ? I18n.T("Codex 표준 속도 기준  ·  실제 청구량과 다를 수 있음",
                              "Standard rates • estimates only")
                     : I18n.T("단가가 없는 모델이 있어 비율 계산을 보류했습니다",
                              "A model has no rate. Estimates are unavailable."),
               18, 530, 12, amber);
        TextAt(I18n.T("다른 기기와 ChatGPT 사용분도 이 PC의 채팅에 배분될 수 있습니다.",
                      "Other devices and ChatGPT may inflate local estimates."),
               18, 552, 12, muted);
        DateTime date;
        DateTime.TryParse(data.Stamp, out date);
        TextAt((connected
                    ? SourceLabel()
                    : I18n.T("한도 기록  ", "Snapshot  ") + date.ToLocalTime().ToString("MM/dd HH:mm:ss")) +
                   (errors > 0 ? I18n.T("  ·  오류 ", "  ·  Errors ") + errors + I18n.T("건", "") : ""),
               18, 575, 12, muted);
        TextAt(I18n.T("새로고침", "Refresh"), 460, 574, 13, green, true, true);
    }
    void Page(int n)
    {
        firstRow = Math.Max(0, Math.Min(VisibleChats.Count - 7, firstRow + n));
        Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (weeklyView && selectedId == null)
            Page(e.Delta > 0 ? -1 : 1);
    }
    void ChatClick(int x, int y)
    {
        if (y >= 568)
        {
            RefreshData(true);
            return;
        }
        var current = Limits.FirstOrDefault(l => l.Minutes == 10080);
        if (selectedId != null && current != null && (data.Split.Cut > 0 || current.Left == 0))
        {
            if (!fullWeek)
            {
                if (y >= 455 && y < 510)
                {
                    if (x >= 245)
                        fullWeek = true;
                    else
                    {
                        selectedId = null;
                        modelIndex = 0;
                    }
                }
                Invalidate();
                return;
            }
            if (y >= 218 && y < 265)
                modelIndex++;
            else
            {
                fullWeek = false;
                modelIndex = 0;
            }
            Invalidate();
            return;
        }
        fullWeek = false;
        if (selectedId != null)
        {
            if (y >= 218 && y < 265)
                modelIndex++;
            else
            {
                selectedId = null;
                modelIndex = 0;
            }
        }
        else if (y >= 160 && y < 482)
        {
            int n = firstRow + (y - 160) / 46;
            if (n < VisibleChats.Count)
                selectedId = VisibleChats[n].Id;
        }
        else if (y >= 482 && y < 516)
            Page(x < 385 ? -7 : 7);
        Invalidate();
    }
    void Switch(bool chat, Screen target = null)
    {
        weeklyView = chat;
        fullWeek = false;
        selectedId = null;
        modelIndex = 0;
        Open(false, target);
        TopMost = true;
        Activate();
    }
    class DockBar : Form
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Rect
        {
            public int L, T, R, B;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr h, out Rect r);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int width, int height,
                                        uint flags);
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")]
        static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")]
        static extern uint GetPixel(IntPtr dc, int x, int y);
        bool light;
        void MatchBackground(int x, int y)
        {
            IntPtr dc = GetDC(IntPtr.Zero);
            if (dc == IntPtr.Zero)
                return;
            try
            {
                uint rgb = GetPixel(dc, x, y);
                if (rgb == 0xffffffff)
                    return;
                Color c = ColorTranslator.FromWin32((int)rgb);
                light = c.R * 299 + c.G * 587 + c.B * 114 >= 145000;
                if (BackColor != c)
                    BackColor = c;
                app.MatchTheme(c, light);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, dc);
            }
        }
        Leaf app;
        protected override bool ShowWithoutActivation
        {
            get {
                return true;
            }
        }
        protected override CreateParams CreateParams
        {
            get {
                var p = base.CreateParams;
                p.ExStyle |= 0x08000080;
                return p;
            }
        }
        public DockBar(Leaf a)
        {
            app = a;
            Text = "Quota Leaf Taskbar";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = C(app.bg);
            Cursor = Cursors.Hand;
            ContextMenuStrip = a.menu;
            MouseClick += delegate(object o, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    bool chat = e.X >= Width * 232 / 306;
                    if (app.Visible && app.weeklyView == chat && !app.compact &&
                        Screen.FromControl(app).DeviceName == Screen.FromControl(this).DeviceName)
                        app.Hide();
                    else
                    {
                        app.MatchTheme(BackColor, light);
                        app.Switch(chat, Screen.FromControl(this));
                    }
                }
            };
        }
        public static List<IntPtr> Taskbars()
        {
            var bars = new List<IntPtr>();
            var main = FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero)
                bars.Add(main);
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero &&
                   !bars.Contains(h))
                bars.Add(h);
            return bars;
        }
        public void Sync(IntPtr task)
        {
            Rect r, p;
            if (!IsWindowVisible(task))
            {
                Hide();
                return;
            }
            if (task == IntPtr.Zero || !GetWindowRect(task, out r) || r.R - r.L < 400 || r.B - r.T < 16)
            {
                Hide();
                return;
            }
            var screen = Screen.FromHandle(task).Bounds;
            if (r.T >= screen.Bottom - 3 || r.B <= screen.Top + 3)
            {
                Hide();
                return;
            }
            IntPtr fg = GetForegroundWindow();
            if (fg != task && GetWindowRect(fg, out p) && p.L <= screen.Left && p.T <= screen.Top &&
                p.R >= screen.Right && p.B >= screen.Bottom && fg != FindWindow("Progman", null) &&
                fg != FindWindow("WorkerW", null))
            {
                Hide();
                return;
            }
            int h = r.B - r.T, x = r.L + h / 6;
            var pulse = FindWindowEx(task, IntPtr.Zero, "CodexPulseNativeTaskbarWidget", null);
            if (pulse != IntPtr.Zero && IsWindowVisible(pulse) && GetWindowRect(pulse, out p))
                x = Math.Max(x, p.R + h / 6);
            int width = (int)(Math.Min(h * 306 / 48, (r.R - r.L) * 0.25) * Prefs.Current.Size / 100.0);
            width = Math.Max(245, Math.Min(width, (r.R - r.L) - 24));
            if (Prefs.Current.Above || x + width > r.L + (r.R - r.L) * 0.34)
            {
                x = r.L + 6;
                r.T += (r.T <= screen.Top + 5 ? h : -h);
            }
            x = Math.Min(r.R - width - 6, Math.Max(r.L + 6, x + Prefs.Current.Offset));
            MatchBackground(x + width + 4, r.B - h / 2);
            if (!Visible)
            {
                Bounds = new Rectangle(x, r.T + 3, width, h - 6);
                Show();
            }
            SetWindowPos(Handle, new IntPtr(-1), x, r.T + 3, width, h - 6, 0x0010);
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float sx = Width / 306f, sy = Height / 44f;
            g.ScaleTransform(sx, sy);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var w = app.MainLimit();
            var weekly = app.Limits.FirstOrDefault(l => l.Minutes == 10080);
            using (var f = new Font(I18n.FontName, 11.5f, FontStyle.Bold, GraphicsUnit.Pixel)) using (
                var small = new Font(
                    I18n.FontName, 10.2f, FontStyle.Bold,
                    GraphicsUnit
                        .Pixel)) using (var number =
                                            new Font(
                                                "Segoe UI", 14.5f, FontStyle.Bold,
                                                GraphicsUnit
                                                    .Pixel)) using (var accent =
                                                                        new SolidBrush(C(
                                                                            w != null && w.Left <= 20
                                                                                ? (light ? "994600"
                                                                                         : "FFCB79")
                                                                                : (light
                                                                                       ? "007968"
                                                                                       : "60E6B" +
                                                                                             "A")))) using (var m =
                                                                                                                new SolidBrush(C(
                                                                                                                    light
                                                                                                                        ? "495B72"
                                                                                                                        : "9FB2BE"))) using (var b =
                                                                                                                                                 new SolidBrush(C(
                                                                                                                                                     light
                                                                                                                                                         ? "192638"
                                                                                                                                                         : "F0F5F6"))) using (var rule =
                                                                                                                                                                                  new Pen(
                                                                                                                                                                                      C(light
                                                                                                                                                                                            ? "B4C0C8"
                                                                                                                                                                                            : "526272"),
                                                                                                                                                                                      0.8f)) using (var center = new StringFormat {
                Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                if (app.connected)
                {
                    using (var dot = new SolidBrush(C(app.Online    ? (light ? "007968" : "60E6BA")
                                                      : app.syncing ? (light ? "495B72" : "9FB2BE")
                                                                    : (light ? "994600" : "FFCB79"))))
                        g.FillEllipse(dot, 128, 9, 4, 4);
                }
                g.DrawLine(rule, 126, 6, 126, 38);
                g.DrawLine(rule, 232, 6, 232, 38);
                string[] labels = { "CPU", "GPU", "RAM" },
                         values = { app.cpu + "%", app.GpuText, app.ram + "%" };
                for (int i = 0; i < 3; i++)
                {
                    g.DrawString(labels[i], f, m, new RectangleF(i * 41, 2, 41, 18), center);
                    g.DrawString(values[i], number, b, new RectangleF(i * 41, 19, 41, 22), center);
                }
                string credit = w == null ? null : w.Credits(true);
                if (credit != null)
                {
                    g.DrawString(I18n.T("크레딧", "Credits"), small, m, new RectangleF(132, 1, 40, 20),
                                 center);
                    g.DrawString(credit, credit.Length > 6 ? small : f, b, new RectangleF(172, 1, 59, 20),
                                 center);
                }
                else
                {
                    g.DrawString(w != null && w.Minutes != 10080 ? app.Label(w)
                                                                 : I18n.T("주간 잔여", "Weekly"),
                                 f, m, new RectangleF(131, 1, 56, 20), center);
                    g.DrawString(app.Pct(w), number, accent, new RectangleF(186, 1, 42, 20), center);
                }
                g.DrawString(w == null
                                 ? (app.ready ? I18n.T("기록 없음", "No data") : I18n.T("집계 중", "Loading"))
                                 : w.When.ToString("M'/'d HH:mm") + I18n.T(" 초기화", " reset"),
                             w != null && w.When.Month >= 10 && w.When.Day >= 10 ? small : f, b,
                             new RectangleF(126, 21, 106, 20), center);
                g.DrawString(weekly == null || weekly.When <= DateTime.Now
                                 ? I18n.T("채팅", "Chats")
                                 : I18n.T("채팅 " + app.VisibleChats.Count + "개",
                                          app.VisibleChats.Count + " chats"),
                             f, b, new RectangleF(232, 1, 74, 20), center);
                g.DrawString(I18n.T("소진량  ›", "Usage  ›"), f, accent, new RectangleF(232, 21, 74, 20),
                             center);
            }
        }
    }
}
