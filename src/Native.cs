using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NvWriteWatch
{
    static class Native
    {
        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [StructLayout(LayoutKind.Sequential)]
        public struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [DllImport("ntdll.dll")]
        public static extern int NtQuerySystemInformation(int infoClass, IntPtr buffer, int length, out int returnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetProcessIoCounters(IntPtr process, out IO_COUNTERS counters);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentProcess();

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr handle);

        /// <summary>Asks Windows 10/11 to draw a dark title bar for the window.</summary>
        public static void UseDarkTitleBar(IntPtr hwnd)
        {
            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(hwnd, 20, ref on, 4) != 0)   // Windows 10 20H1+ / Windows 11
                    DwmSetWindowAttribute(hwnd, 19, ref on, 4);        // older Windows 10 builds
            }
            catch { }
        }
    }

    class ProcSample
    {
        public int Pid;
        public string Name;
        public ulong WriteBytes;
    }

    /// <summary>
    /// Reads per-process write counters (the same "I/O write bytes" figure Task Manager shows).
    /// Primary source: NtQuerySystemInformation(SystemProcessInformation), which returns counters
    /// for every process, including SYSTEM services, without needing administrator rights.
    /// </summary>
    static class IoReader
    {
        const int SystemProcessInformation = 5;
        const int STATUS_INFO_LENGTH_MISMATCH = unchecked((int)0xC0000004);

        // x64 SYSTEM_PROCESS_INFORMATION field offsets (the exe is built x64-only).
        const int OffNext = 0;
        const int OffImageNameLength = 56;
        const int OffImageNameBuffer = 64;
        const int OffPid = 80;
        const int OffWriteTransferCount = 240;

        public static List<ProcSample> ReadAll()
        {
            int size = 1 << 20;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                IntPtr buf = Marshal.AllocHGlobal(size);
                try
                {
                    int needed;
                    int status = Native.NtQuerySystemInformation(SystemProcessInformation, buf, size, out needed);
                    if (status == STATUS_INFO_LENGTH_MISMATCH)
                    {
                        size = Math.Max(size * 2, needed + 128 * 1024);
                        continue;
                    }
                    if (status != 0) return null;

                    var list = new List<ProcSample>();
                    long offset = 0;
                    while (true)
                    {
                        IntPtr entry = new IntPtr(buf.ToInt64() + offset);
                        int next = Marshal.ReadInt32(entry, OffNext);
                        int nameLen = (ushort)Marshal.ReadInt16(entry, OffImageNameLength);
                        IntPtr namePtr = Marshal.ReadIntPtr(entry, OffImageNameBuffer);
                        string name = (nameLen > 0 && namePtr != IntPtr.Zero) ? Marshal.PtrToStringUni(namePtr, nameLen / 2) : "";
                        var s = new ProcSample();
                        s.Pid = (int)Marshal.ReadIntPtr(entry, OffPid).ToInt64();
                        s.Name = name;
                        s.WriteBytes = (ulong)Marshal.ReadInt64(entry, OffWriteTransferCount);
                        list.Add(s);
                        if (next == 0) break;
                        offset += next;
                    }
                    return list;
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                }
            }
            return null;
        }

        /// <summary>
        /// Verifies the structure layout on this Windows build by finding this app's own entry and
        /// comparing its name and write counter with GetProcessIoCounters. If anything doesn't match,
        /// the app falls back to per-process handles instead of trusting the kernel list.
        /// </summary>
        public static bool SelfCheck()
        {
            try
            {
                if (IntPtr.Size != 8) return false;
                int me = Process.GetCurrentProcess().Id;
                string myName = Path.GetFileName(Application.ExecutablePath);
                Native.IO_COUNTERS before, after;
                if (!Native.GetProcessIoCounters(Native.GetCurrentProcess(), out before)) return false;
                var all = ReadAll();
                Native.GetProcessIoCounters(Native.GetCurrentProcess(), out after);
                if (all == null) return false;
                foreach (var p in all)
                {
                    if (p.Pid != me) continue;
                    return string.Equals(p.Name, myName, StringComparison.OrdinalIgnoreCase)
                        && p.WriteBytes >= before.WriteTransferCount
                        && p.WriteBytes <= after.WriteTransferCount;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Fallback: open each matching process and read its counters directly.</summary>
        public static Dictionary<int, ulong> ReadByHandles(string exeName, out bool accessDenied)
        {
            accessDenied = false;
            var result = new Dictionary<int, ulong>();
            string bare = Path.GetFileNameWithoutExtension(exeName);
            Process[] procs;
            try { procs = Process.GetProcessesByName(bare); }
            catch { return result; }
            foreach (var p in procs)
            {
                try
                {
                    IntPtr h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, p.Id);
                    if (h == IntPtr.Zero) { accessDenied = true; continue; }
                    try
                    {
                        Native.IO_COUNTERS c;
                        if (Native.GetProcessIoCounters(h, out c)) result[p.Id] = c.WriteTransferCount;
                        else accessDenied = true;
                    }
                    finally { Native.CloseHandle(h); }
                }
                catch { accessDenied = true; }
                finally { p.Dispose(); }
            }
            return result;
        }
    }
}
