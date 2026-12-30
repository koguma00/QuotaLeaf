using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

// Only synthetic data. This entry point is compiled separately from the app.
partial class Leaf
{
    public static void RenderExamples()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Prefs.Current = new Prefs { Korean = false, Titles = true };
        using (var app = new Leaf(true, false))
        {
            var r = new Record { Plan = "Pro", Stamp = DateTime.UtcNow.ToString("o") };
            r.Limits.Add(new Limit { Minutes = 10080, Left = 68,
                                     Reset = DateTimeOffset.Now.AddDays(4).ToUnixTimeSeconds() });
            int[] points = { 7, 13, 8, 16, 9, 3, 12, 18, 10, 15, 20, 7, 11, 16 };
            for (int i = 0; i < points.Length; i++)
                r.Days[DateTime.Today.AddDays(i - 13).ToString(
                    "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)] = points[i] * 120000L;
            r.Longest = 4230000;
            string[] projects = { "Atlas", "Orchard", "Atlas", "Notebook", "Sandbox" };
            string[] tasks = { "Improve keyboard navigation", "Compare image sizes", "Add pagination tests",
                               "Review the release checklist", "Try a new color scheme" };
            for (int i = 0; i < tasks.Length; i++)
            {
                var chat = new Chat { Id = "sample-" + i, Project = projects[i], Name = tasks[i] };
                var u = new Usage { Input = 50000 * (5 - i), Cached = 300000 * (5 - i),
                                    Output = 17000 * (5 - i) };
                const string model = "gpt-6.3-astra";
                chat.Models[model] = u;
                chat.Cost = u.Cost(Chat.Rates[model]);
                r.Chats.Add(chat);
            }
            app.data = r;
            Prefs.Current.Connected = true;
            app.server =
                new AccountSnapshot { At = DateTime.Now, Limits = r.Limits, Plan = "Pro", Lifetime = 54612000,
                                      Peak = 2880000,    Longest = 4230,    Streak = 14,  Best = 21 };
            foreach (var d in r.Days.OrderBy(pair => pair.Key).Take(13))
                app.server.Days[d.Key] = d.Value;
            app.ready = true;
            app.files = 5;
            app.cpu = 24;
            app.gpu = 38;
            app.ram = 56;
            for (int i = 0; i < 36; i++)
            {
                app.cpus.Add(points[i % 14] * 2);
                app.gpus.Add(points[(i + 6) % 14] * 3);
                app.rams.Add(46 + points[i % 14]);
            }
            foreach (bool ko in new[] { false, true })
            {
                Prefs.Current.Korean = ko;
                string suffix = ko ? "-ko" : "";
                foreach (string page in new[] { "dashboard", "chats", "detail" })
                {
                    app.weeklyView = page != "dashboard";
                    app.selectedId = page == "detail" ? r.Chats[0].Id : null;
                    using (var b = new Bitmap(app.Width, app.Height))
                    {
                        app.DrawToBitmap(b, app.ClientRectangle);
                        b.Save("assets/" + page + suffix + ".png", System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                using (var bar = new DockBar(app))
                {
                    bar.Size = new Size(612, 88);
                    bar.BackColor = Color.FromArgb(237, 237, 237);
                    typeof(DockBar)
                        .GetField("light", System.Reflection.BindingFlags.NonPublic |
                                               System.Reflection.BindingFlags.Instance)
                        .SetValue(bar, true);
                    using (var b = new Bitmap(612, 88))
                    {
                        bar.DrawToBitmap(b, bar.ClientRectangle);
                        b.Save("assets/widget" + suffix + ".png", System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
            }
        }
    }
}
class Examples
{
    [STAThread]
    static void Main()
    {
        Leaf.RenderExamples();
    }
}
