using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;

[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[assembly:System.Reflection.AssemblyTitle("Quota Leaf")]
[assembly:System.Reflection.AssemblyProduct("Quota Leaf")]
[assembly:System.Reflection.AssemblyVersion("0.3.0.0")]

static class I18n
{
    public static string T(string ko, string en)
    {
        return Prefs.Current.Korean ? ko : en;
    }
    public static string FontName
    {
        get {
            return T("Malgun Gothic", "Segoe UI");
        }
    }
}

public class Prefs
{
    public static Prefs Current = new Prefs();
    public bool Korean = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ko";
    public bool Alerts, Titles, Above, Connected;
    public int Size = 100, Offset = 0;
    public List<string> Disabled = new List<string>();
    public bool Display(string id)
    {
        return !Disabled.Contains(id);
    }
    static string PathName
    {
        get {
            return Path.Combine(Scan.Home, "settings.json");
        }
    }
    public static void Load()
    {
        try
        {
            Current =
                new JavaScriptSerializer().Deserialize<Prefs>(File.ReadAllText(PathName)) ?? new Prefs();
        }
        catch
        {
            Current = new Prefs();
        }
        if (Current.Disabled == null)
            Current.Disabled = new List<string>();
        Current.Size = Math.Min(125, Math.Max(70, Current.Size));
        Current.Offset = Math.Min(4000, Math.Max(0, Current.Offset));
    }
    public static void Save()
    {
        Directory.CreateDirectory(Scan.Home);
        File.WriteAllText(PathName, new JavaScriptSerializer().Serialize(Current));
    }
}

// Only manage a shortcut if it targets this copy of the executable.
static class Startup
{
    static string Link
    {
        get {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                                "QuotaLeaf.lnk");
        }
    }
    public static bool Manage(bool? enable = null)
    {
        return ManageAt(Link, enable);
    }
    internal static bool ManageAt(string Link, bool? enable = null)
    {
        if (!File.Exists(Link) && enable != true)
            return false;
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        dynamic shortcut = null;
        try
        {
            shortcut = shell.CreateShortcut(Link);
            if (File.Exists(Link) && !String.Equals((string)shortcut.TargetPath, Application.ExecutablePath,
                                                    StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException(I18n.T("다른 설치의 시작 바로 가기가 있습니다.",
                                             "Another copy owns the startup shortcut."));
            }
            if (enable == true)
            {
                shortcut.TargetPath = Application.ExecutablePath;
                shortcut.Arguments = "--tray";
                shortcut.WorkingDirectory = Application.StartupPath;
                shortcut.Save();
            }
            else if (enable == false)
                File.Delete(Link);
            return File.Exists(Link);
        }
        finally
        {
            if (shortcut != null)
                Marshal.FinalReleaseComObject(shortcut);
            Marshal.FinalReleaseComObject(shell);
        }
    }
}

partial class Leaf
{
    ToolStripMenuItem AddItem(ToolStripItemCollection items, string title, bool selected, Action action)
    {
        var item = new ToolStripMenuItem(title) { Checked = selected };
        item.Click += delegate
        {
            try
            {
                action();
                Prefs.Save();
                Invalidate();
                SyncBars();
                IconUpdate();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Quota Leaf");
            }
        };
        items.Add(item);
        return item;
    }
    void BuildMenu()
    {
        alerts = Prefs.Current.Alerts;
        ContextMenuStrip = menu;
        menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs args)
        {
            while (menu.Items.Count > 0)
                menu.Items[0].Dispose();
            var p = Prefs.Current;
            var items = menu.Items;
            items.Add(I18n.T("대시보드", "Dashboard"), null, delegate { Switch(false); });
            items.Add(I18n.T("채팅별 주간 사용", "Weekly chats"), null, delegate { Switch(true); });
            items.Add(I18n.T("미니 위젯", "Mini widget"), null, delegate { Open(true); });
            items.Add(I18n.T("트레이로 숨기기", "Hide to tray"), null, delegate { Hide(); });
            items.Add(I18n.T("새로고침", "Refresh"), null, delegate { RefreshData(true); });
            AddItem(items,
                    I18n.T("Connected Mode  ·  Codex 로그인 사용", "Connected Mode  ·  Use Codex sign-in"),
                    p.Connected, ToggleConnection);
            items.Add(new ToolStripSeparator());
            var display = new ToolStripMenuItem(I18n.T("모니터 및 위치", "Displays and position"));
            items.Add(display);
            var sub = display.DropDownItems;
            foreach (var screen in Screen.AllScreens)
            {
                string id = screen.DeviceName;
                AddItem(sub,
                        id.Replace(@"\\.\", "") + "  " + screen.Bounds.Width + " × " + screen.Bounds.Height,
                        p.Display(id), delegate {
                            if (!p.Disabled.Remove(id))
                                p.Disabled.Add(id);
                        });
            }
            sub.Add(new ToolStripSeparator());
            AddItem(sub, I18n.T("작업표시줄 바로 위", "Above taskbar"), p.Above,
                    delegate { p.Above = !p.Above; });
            foreach (int width in new[] { 75, 90, 100, 115, 125 })
            {
                int size = width;
                AddItem(sub, I18n.T("너비 ", "Width ") + size + "%", size == p.Size,
                        delegate { p.Size = size; });
            }
            AddItem(sub, I18n.T("왼쪽으로 40px", "Move left 40px"), false,
                    delegate { p.Offset = Math.Max(0, p.Offset - 40); });
            AddItem(sub, I18n.T("오른쪽으로 40px", "Move right 40px"), false,
                    delegate { p.Offset = Math.Min(4000, p.Offset + 40); });
            AddItem(sub, I18n.T("위치 초기화", "Reset layout"), false, delegate {
                p.Offset = 0;
                p.Size = 100;
                p.Above = false;
                p.Disabled.Clear();
            });
            AddItem(items, I18n.T("채팅 제목과 프로젝트 표시", "Show chat and project names"), p.Titles,
                    delegate {
                        p.Titles = !p.Titles;
                        RefreshData();
                    });
            AddItem(items, I18n.T("한도 및 초기화 알림", "Quota and reset alerts"), p.Alerts, delegate {
                alerts = p.Alerts = !p.Alerts;
                CheckAlert();
            });
            try
            {
                bool auto = Startup.Manage();
                AddItem(items, I18n.T("로그인할 때 실행", "Start at sign-in"), auto,
                        delegate { Startup.Manage(!auto); });
            }
            catch
            {
                items.Add(I18n.T("시작 바로 가기 사용 불가", "Startup shortcut unavailable")).Enabled = false;
            }
            AddItem(items, p.Korean ? "Switch to English" : "한국어로 전환", false,
                    delegate { p.Korean = !p.Korean; });
            items.Add(new ToolStripSeparator());
            items.Add(I18n.T("종료", "Quit") + "  ·  v0.3.0", null, delegate { Close(); });
            args.Cancel = false;
        };
        menu.Items.Add("Quota Leaf");
    }
}
