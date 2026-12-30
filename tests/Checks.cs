using System;
using System.IO;
using System.Linq;
using D = System.Collections.Generic.Dictionary<string, object>;
class Checks
{
    static void Verify(bool c, string test)
    {
        if (!c)
            throw new Exception(test);
        Console.WriteLine("PASS " + test);
    }
    [STAThread]
    static void Main()
    {
        Prefs.Current = new Prefs();
        Scan.Root = Path.GetFullPath("build/fixture-" + Guid.NewGuid().ToString("N"));
        Scan.Home = Path.Combine(Scan.Root, "cache");
        int n, e;
        Verify(Scan.Run(out n, out e).Chats.Count == 0 && n == 0, "missing session folder");
        Verify(!Prefs.Current.Titles && !Prefs.Current.Alerts && !Prefs.Current.Connected,
               "privacy defaults");
        Prefs.Current.Korean = false;
        Prefs.Current.Disabled.Add("display-test");
        Prefs.Save();
        Prefs.Current = new Prefs();
        Prefs.Load();
        Verify(!Prefs.Current.Display("display-test") && !Prefs.Current.Korean, "settings round trip");
        Verify(I18n.T("가", "a") == "a", "English labels");
        Prefs.Current.Korean = true;
        Verify(I18n.T("가", "a") == "가", "Korean labels");
        Directory.CreateDirectory(Path.Combine(Scan.Root, "sessions"));
        string f = Path.Combine(Scan.Root, "sessions", "sample.jsonl");
        string a = "{\"timestamp\":\"2026-12-29T10:00:00Z\",\"type\":\"event_msg\",\"payload\":{\"type\":" +
                   "\"token_count\",\"info\":{\"total_token_usage\":{\"total_tokens\":9999},\"last_token_" +
                   "usage\":{\"total_tokens\":123}},\"rate_limits\":{\"limit_id\":\"codex\",\"primary\":{" +
                   "\"used_percent\":30,\"window_minutes\":300,\"resets_at\":1800000000},\"secondary\":{" +
                   "\"used_percent\":90,\"window_minutes\":10080,\"resets_at\":1800000001}}}}\n";
        File.WriteAllText(f, a + a);
        Record r = Scan.Run(out n, out e);
        Verify(r.Limits.Count == 2 && r.Limits[0].Left == 70 && r.Limits[1].Left == 10, "two windows");
        Verify(r.Days.Values.Sum() == 123, "repeat and inherited baseline");
        File.AppendAllText(f, a.Replace("9999", "10122").TrimEnd());
        Verify(Scan.Run(out n, out e).Days.Values.Sum() == 123, "ignore incomplete record");
        File.AppendAllText(f, "\n");
        Verify(Scan.Run(out n, out e).Days.Values.Sum() == 246, "incremental read");
        File.WriteAllText(f, a.Replace("1800000001", "1000000000"));
        r = Scan.Run(out n, out e);
        Verify(r.Limits[1].When < DateTime.Now && r.Days.Values.Sum() == 123, "expired and truncated file");
        Verify(e == 0, "zero errors");
        string ctx = "{\"timestamp\":\"2026-12-30T07:00:00Z\",\"type\":\"turn_context\",\"payload\":{" +
                     "\"model\":\"gpt-6.3-astra\"}}\n";
        string tok =
            a.Replace("2026-12-29T10:00:00Z", "2026-12-30T07:00:01Z")
                .Replace("1800000001", "1799212339")
                .Replace("\"total_tokens\":123", "\"total_tokens\":123,\"input_tokens\":100," +
                                                     "\"cached_input_tokens\":90,\"output_tokens\":23");
        File.WriteAllText(f, "");
        Scan.Run(out n, out e);
        File.WriteAllText(f, ctx + tok + tok);
        r = Scan.Run(out n, out e);
        Verify(r.Chats.Count == 1 && Math.Abs(r.Chats[0].Cost - 0.0259) < 1e-9,
               "Astra standard credit weighting, no double counting");
        File.AppendAllText(f, ctx.Replace("6.3-astra", "6.2-sol") + tok.Replace("9999", "10122"));
        r = Scan.Run(out n, out e);
        Verify(r.Chats[0].Models.Count == 2 && Math.Abs(r.Chats[0].Cost - 0.032375) < 1e-9, "model switch");
        File.AppendAllText(f, ctx.Replace("gpt-6.3-astra", "unknown") + tok.Replace("9999", "10245"));
        r = Scan.Run(out n, out e);
        Verify(r.Chats[0].Unknown, "unsupported price");
        File.AppendAllText(f, ctx + tok.Replace("9999", "10368")
                                        .Replace("2026-12-30", "2027-01-06")
                                        .Replace("1799212339", "1799817139"));
        r = Scan.Run(out n, out e);
        Verify(!r.Chats[0].Unknown && r.Chats[0].Models.Count == 1 &&
                   Math.Abs(r.Chats[0].Cost - 0.0259) < 1e-9,
               "weekly reset");
        Verify(r.Chats[0].Name == "" && r.Chats[0].Project == "", "hidden metadata");
        var archived = Directory.CreateDirectory(Path.Combine(Scan.Root, "archived_sessions"));
        File.Copy(f, Path.Combine(archived.FullName, "sample.jsonl"));
        r = Scan.Run(out n, out e);
        Verify(n == 1, "archived copy deduplication");
        string cache = Directory.GetFiles(Scan.Home, "counts-*.json").Single();
        Verify(!File.ReadAllText(cache).Contains("turn_context"), "aggregate cache excludes raw events");
        Scan.Root = Path.Combine(Scan.Root, "empty");
        Verify(Scan.Run(out n, out e).Chats.Count == 0 && n == 0, "different Codex home");
        Verify(Directory.GetFiles(Scan.Home, "counts-*.json").Length == 1, "read-only empty scan");
        var chat = new Chat { Id = "sample-123456", Name = "Review navigation", Project = "Atlas" };
        chat.Models["sample-model"] = new Usage();
        Verify(Leaf.ChatLabel(chat).EndsWith("123456") && Leaf.ChatSubtitle(chat) == "sample-model",
               "hidden titles use alias and model even with loaded metadata");
        Prefs.Current.Titles = true;
        Verify(Leaf.ChatLabel(chat) == chat.Name && Leaf.ChatSubtitle(chat) == chat.Project,
               "chat first and project second");
        chat.Name = " ";
        Verify(Leaf.ChatLabel(chat).EndsWith("123456"), "empty title uses chat alias");
        Prefs.Current.Titles = false;
        long reset = DateTimeOffset.UtcNow.AddDays(2).ToUnixTimeSeconds();
        var w = new D { { "usedPercent", 98.5 }, { "resetsAt", reset }, { "windowDurationMins", 10080 } };
        var bucket = new D { { "primary", w }, { "planType", "pro" } };
        var response = new D { { "rateLimitsByLimitId", new D { { "codex", bucket } } } };
        var activity =
            new D { { "summary",
                      new D { { "lifetimeTokens", 9876543210L }, { "longestRunningTurnSec", 42 } } },
                    { "dailyUsageBuckets",
                      new object[] { new D { { "startDate", "2026-12-30" }, { "tokens", 31 } } } } };
        var account = AccountSnapshot.Parse(response, activity);
        Verify(account.Limits.Single().Left == 1.5 && account.Plan == "pro", "Codex account limit");
        Verify(account.Lifetime == 9876543210L && account.Longest == 42 && account.Peak == null &&
                   account.Days["2026-12-30"] == 31,
               "partial account summary");
        var local = new Record();
        local.Limits.Add(new Limit { Minutes = 10080, Reset = reset - 4 });
        Verify(account.SameWindow(local), "reset rounding");
        local.Limits[0].Reset -= 604800;
        Verify(!account.SameWindow(local), "no cross-week allocation");
        Verify(AccountSnapshot.Parse(new D { { "rateLimits", bucket } }, null).Limits.Count == 1,
               "limits without statistics");
        Verify(AccountSnapshot.Parse(null, activity) == null, "no limits uses local");
        bucket["limitId"] = "other";
        Verify(AccountSnapshot.Parse(new D { { "rateLimits", bucket } }, null) == null,
               "reject unrelated bucket");
        w["usedPercent"] = 100;
        Verify(AccountSnapshot.Parse(response, null).Limits[0].Left == 0, "zero remaining is valid");
        w["resetsAt"] = 1;
        Verify(AccountSnapshot.Parse(response, null) == null, "expired account snapshot");
        Prefs.Current.Connected = true;
        Prefs.Save();
        Prefs.Current = new Prefs();
        Prefs.Load();
        Verify(Prefs.Current.Connected, "opt-in persists");
        Prefs.Current.Connected = false;
        string scratchLink = Path.Combine(Scan.Home, "test-only.lnk");
        Verify(Startup.ManageAt(scratchLink, true), "create isolated shortcut");
        Verify(Startup.ManageAt(scratchLink), "read isolated shortcut");
        Verify(!Startup.ManageAt(scratchLink, false), "remove isolated shortcut");
        using (var app = new Leaf(true, false))
        {
            using (var img = new System.Drawing.Bitmap(app.Width, app.Height))
            {
                app.DrawToBitmap(img, app.ClientRectangle);
                Verify(img.Width > 0, "dashboard with no sessions");
            }
        }
    }
}
