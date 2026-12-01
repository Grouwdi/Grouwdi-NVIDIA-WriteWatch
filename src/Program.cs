using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace NvWriteWatch
{
    static class Program
    {
        public const string AppName = "NV Write Watch";
        public const string AppVersion = "1.0.0";

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            bool createdNew;
            using (var mutex = new Mutex(true, @"Local\NvWriteWatch_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    // Already running: ask the existing instance to show its window, then exit.
                    try
                    {
                        var ev = EventWaitHandle.OpenExisting(@"Local\NvWriteWatch_Show");
                        ev.Set();
                    }
                    catch { }
                    return;
                }

                try { SetProcessDPIAware(); } catch { }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                bool startInTray = false, demo = false;
                foreach (var a in args)
                {
                    if (a.Equals("--tray", StringComparison.OrdinalIgnoreCase)) startInTray = true;
                    if (a.Equals("--demo", StringComparison.OrdinalIgnoreCase)) demo = true;
                }

                var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\NvWriteWatch_Show");
                Application.Run(new MainForm(startInTray, demo, showEvent));
                GC.KeepAlive(mutex);
            }
        }
    }
}
