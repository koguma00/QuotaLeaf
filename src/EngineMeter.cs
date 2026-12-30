using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Fallback for WDDM drivers exposing GPU Engine counters. Sum processes per
// physical engine and show the busiest engine across adapters.
static class EngineMeter
{
    [StructLayout(LayoutKind.Sequential)]
    struct Item
    {
        public IntPtr Name;
        public uint Status;
        public double Value;
    }
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhOpenQuery(string source, IntPtr data, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr data, out IntPtr counter);
    [DllImport("pdh.dll")]
    static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")]
    static extern uint PdhCloseQuery(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count,
                                                   IntPtr buffer);
    static IntPtr query, counter;
    static DateTime retry;
    public static void Free()
    {
        if (query != IntPtr.Zero)
        {
            PdhCloseQuery(query);
            query = IntPtr.Zero;
        }
    }
    static int Fail()
    {
        Free();
        retry = DateTime.UtcNow.AddMinutes(1);
        return -1;
    }
    public static int Read()
    {
        if (DateTime.UtcNow < retry)
            return -1;
        try
        {
            if (query == IntPtr.Zero)
            {
                if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0 ||
                    PdhAddEnglishCounter(query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero,
                                         out counter) != 0)
                    return Fail();
                PdhCollectQueryData(query);
                return -1;
            }
            if (PdhCollectQueryData(query) != 0)
                return Fail();
            uint size = 0, count;
            PdhGetFormattedCounterArray(counter, 512, ref size, out count, IntPtr.Zero);
            if (size == 0 || size > 16777216)
                return Fail();
            var buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                if (PdhGetFormattedCounterArray(counter, 512, ref size, out count, buffer) != 0)
                    return -1;
                var sums = new Dictionary<string, double>();
                double peak = -1;
                int step = Marshal.SizeOf(typeof(Item));
                for (int i = 0; i < count && (i + 1) * step <= size; i++)
                {
                    var v = (Item)Marshal.PtrToStructure(IntPtr.Add(buffer, i * step), typeof(Item));
                    if (v.Status > 1 || v.Name == IntPtr.Zero || Double.IsNaN(v.Value))
                        continue;
                    string key = Marshal.PtrToStringUni(v.Name);
                    int pos = key.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
                    if (pos >= 0)
                        key = key.Substring(pos);
                    double prior;
                    sums.TryGetValue(key, out prior);
                    peak = Math.Max(peak, sums[key] = prior + v.Value);
                }
                return (int)Math.Min(100, Math.Round(peak));
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            return Fail();
        }
    }
}
