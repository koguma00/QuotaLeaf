using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

public class Usage
{
    public long Input, Cached, Output;
    public void Add(long input, long cached, long output)
    {
        Input += Math.Max(0, input - cached);
        Cached += cached;
        Output += output;
    }
    public double Cost(double[] rates)
    {
        return (Input * rates[0] + Cached * rates[1] + Output * rates[2]) / 1000000.0;
    }
}
public class Chat
{
    public string Id, Name, Project;
    public Dictionary<string, Usage> Models = new Dictionary<string, Usage>();
    public double Cost, Included, ExtraWeight;
    public bool Unknown;
    public static Dictionary<string, double[]> Rates = new Dictionary<string, double[]> {
        { "gpt-6.3-astra", new[] { 200.0, 10, 1000 } },   { "gpt-6.2-astra", new[] { 200.0, 10, 1000 } },
        { "gpt-6.2-sol", new[] { 50.0, 2.5, 250 } },      { "gpt-6.2-sol-work", new[] { 50.0, 2.5, 250 } },
        { "gpt-6.1-sol", new[] { 50.0, 2.5, 250 } },      { "gpt-6.1-terra", new[] { 25.0, 1.25, 125 } },
        { "gpt-6-astra", new[] { 250.0, 25, 1250 } },     { "gpt-6-sol", new[] { 50.0, 5, 250 } },
        { "gpt-6-luna", new[] { 2.5, 0.25, 12.5 } },      { "gpt-5.6-sol", new[] { 125.0, 12.5, 750 } },
        { "gpt-5.6-terra", new[] { 50.0, 5, 300 } },      { "gpt-5.6-luna", new[] { 5.0, 0.5, 30 } },
        { "gpt-5.3-codex", new[] { 43.75, 4.375, 350 } }, { "gpt-5.2", new[] { 43.75, 4.375, 350 } }
    };
    public static List<Chat> Collect(IEnumerable<Record> rows, Limit weekly)
    {
        var list = new Dictionary<string, Chat>();
        if (weekly == null)
            return new List<Chat>();
        foreach (var r in rows)
        {
            if (Math.Abs(weekly.Reset - r.Week) > 60 || r.Models.Count == 0 || String.IsNullOrEmpty(r.ChatId))
                continue;
            Chat c;
            if (!list.TryGetValue(r.ChatId, out c))
                list[r.ChatId] = c = new Chat { Id = r.ChatId, Name = "", Project = "" };
            foreach (var pair in r.Models)
            {
                Usage u;
                if (!c.Models.TryGetValue(pair.Key, out u))
                    c.Models[pair.Key] = u = new Usage();
                var v = pair.Value;
                u.Add(v.Input + v.Cached, v.Cached, v.Output);
                double[] price;
                if (Rates.TryGetValue(pair.Key, out price))
                    c.Cost += v.Cost(price);
                else
                    c.Unknown = true;
            }
        }
        if (Prefs.Current.Titles)
            Titles.Fill(list);
        return list.Values.OrderByDescending(x => x.Cost).ToList();
    }
}
// Windows system SQLite, opened read-only. Only fetch titles for active chats.
static class Titles
{
    const string lib = "winsqlite3.dll";
    [DllImport(lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int n, out IntPtr st, IntPtr tail);
    [DllImport(lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_step(IntPtr st);
    [DllImport(lib, CallingConvention = CallingConvention.Cdecl)]
    static extern IntPtr sqlite3_column_text16(IntPtr st, int col);
    [DllImport(lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_finalize(IntPtr st);
    [DllImport(lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_close(IntPtr db);
    static byte[] B(string s)
    {
        return Encoding.UTF8.GetBytes(s + "\0");
    }
    public static void Fill(Dictionary<string, Chat> chats)
    {
        if (chats.Count == 0)
            return;
        IntPtr db = IntPtr.Zero, st = IntPtr.Zero;
        try
        {
            var path = Directory.GetFiles(Scan.Root, "state_*.sqlite")
                           .OrderByDescending(File.GetLastWriteTimeUtc)
                           .FirstOrDefault();
            if (!File.Exists(path) || sqlite3_open_v2(B(path), out db, 1, IntPtr.Zero) != 0)
                return;
            var ids =
                chats.Keys
                    .Where(k => System.Text.RegularExpressions.Regex.IsMatch(k, @"\A[0-9a-fA-F-]{36}\z"))
                    .Select(k => "'" + k + "'");
            string from = ",cwd FROM threads WHERE id IN (" + String.Join(",", ids) + ")";
            // Older Codex databases have only title, which can contain the first message.
            string query = "SELECT id,substr(COALESCE(NULLIF(TRIM(name),''),title),1,120)" + from;
            if (sqlite3_prepare_v2(db, B(query), -1, out st, IntPtr.Zero) != 0 &&
                sqlite3_prepare_v2(db, B("SELECT id,substr(title,1,120)" + from), -1, out st, IntPtr.Zero) != 0)
                return;
            while (sqlite3_step(st) == 100)
            {
                Chat c;
                if (!chats.TryGetValue(Marshal.PtrToStringUni(sqlite3_column_text16(st, 0)), out c))
                    continue;
                var title = Marshal.PtrToStringUni(sqlite3_column_text16(st, 1));
                if (!String.IsNullOrWhiteSpace(title))
                    c.Name = title.Replace('\n', ' ').Replace('\r', ' ');
                var path2 = Marshal.PtrToStringUni(sqlite3_column_text16(st, 2));
                if (!String.IsNullOrEmpty(path2))
                    c.Project = Path.GetFileName(path2);
            }
        }
        catch
        {
        }
        finally
        {
            if (st != IntPtr.Zero)
                sqlite3_finalize(st);
            if (db != IntPtr.Zero)
                sqlite3_close(db);
        }
    }
}
