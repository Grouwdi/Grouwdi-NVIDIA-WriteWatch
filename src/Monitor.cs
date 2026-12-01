using System;
using System.Collections.Generic;
using System.IO;

namespace NvWriteWatch
{
    class Snapshot
    {
        public bool Running;
        public int Instances;
        public double RateBps;
        public long WindowBytes;
        public long TotalBytes;
        public string Source = "";
        public string Error;
        public HashSet<int> Pids = new HashSet<int>();
    }

    /// <summary>Samples the target process's cumulative write counter and keeps a rolling window.</summary>
    class WriteMonitor
    {
        public const string TargetExe = "NVDisplay.Container.exe";

        readonly bool demo;
        bool kernelOk;
        readonly Dictionary<int, ulong> last = new Dictionary<int, ulong>();
        readonly Queue<KeyValuePair<DateTime, long>> window = new Queue<KeyValuePair<DateTime, long>>();
        long windowSum;
        long total;
        DateTime lastTime = DateTime.MinValue;
        public readonly List<KeyValuePair<DateTime, double>> RateHistory = new List<KeyValuePair<DateTime, double>>();

        // demo mode state
        ulong demoCounter;
        int demoTick;

        public WriteMonitor(bool demo)
        {
            this.demo = demo;
            kernelOk = !demo && IoReader.SelfCheck();
        }

        public Snapshot Sample(TimeSpan windowSpan)
        {
            DateTime now = DateTime.UtcNow;
            var snap = new Snapshot();
            Dictionary<int, ulong> counts = null;

            if (demo)
            {
                demoTick++;
                // quiet for ~20 s, then simulate the bug (~1.6 MB/s)
                demoCounter += (ulong)(demoTick < 10 ? 2048 : 1700000 + (demoTick % 7) * 90000);
                counts = new Dictionary<int, ulong>();
                counts[4242] = demoCounter;
                counts[4243] = 1000;
                snap.Source = "demo data";
            }
            else if (kernelOk)
            {
                var all = IoReader.ReadAll();
                if (all != null)
                {
                    counts = new Dictionary<int, ulong>();
                    foreach (var p in all)
                        if (string.Equals(p.Name, TargetExe, StringComparison.OrdinalIgnoreCase))
                            counts[p.Pid] = p.WriteBytes;
                    snap.Source = "kernel process counters";
                }
            }

            if (counts == null)
            {
                bool denied;
                counts = IoReader.ReadByHandles(TargetExe, out denied);
                snap.Source = "process handles";
                if (denied) snap.Error = "Windows denied access to the NVIDIA process. Run this app as administrator.";
            }

            long delta = 0;
            foreach (var kv in counts)
            {
                ulong prev;
                if (last.TryGetValue(kv.Key, out prev) && kv.Value >= prev)
                    delta += (long)(kv.Value - prev);
            }
            last.Clear();
            foreach (var kv in counts) last[kv.Key] = kv.Value;

            snap.Instances = counts.Count;
            snap.Running = counts.Count > 0;
            snap.Pids = new HashSet<int>(counts.Keys);

            double secs = lastTime == DateTime.MinValue ? 0 : (now - lastTime).TotalSeconds;
            lastTime = now;
            snap.RateBps = secs > 0 ? delta / secs : 0;
            total += delta;

            // After sleep/hibernate the gap can be longer than the window. Those writes can't be placed
            // in time, so count them in the total but keep them out of the alert window.
            if (secs <= windowSpan.TotalSeconds)
            {
                window.Enqueue(new KeyValuePair<DateTime, long>(now, delta));
                windowSum += delta;
            }
            while (window.Count > 0 && now - window.Peek().Key > windowSpan)
                windowSum -= window.Dequeue().Value;

            RateHistory.Add(new KeyValuePair<DateTime, double>(now, snap.RateBps));
            while (RateHistory.Count > 0 && now - RateHistory[0].Key > windowSpan)
                RateHistory.RemoveAt(0);

            snap.WindowBytes = windowSum;
            snap.TotalBytes = total;
            return snap;
        }

        public static string NvlogPath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    @"NVIDIA Corporation\nvtopps\nct\nvlog.nvlgstg");
            }
        }

        /// <summary>Size of nvlog.nvlgstg in bytes, -1 if missing, -2 if unreadable.</summary>
        public static long NvlogSize()
        {
            try
            {
                var fi = new FileInfo(NvlogPath);
                return fi.Exists ? fi.Length : -1;
            }
            catch { return -2; }
        }
    }
}
