using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Media;
using System.Threading;
using System.Windows.Forms;

namespace NvWriteWatch
{
    class MainForm : Form
    {
        readonly AppSettings settings;
        readonly WriteMonitor monitor;
        readonly System.Windows.Forms.Timer timer;
        readonly NotifyIcon tray;
        readonly EventWaitHandle showEvent;

        // UI
        readonly Label lblTitle, lblSub, lblFooter;
        readonly StatusPill pill;
        readonly StatCard cardRate, cardWindow, cardTotal, cardLog;
        readonly RateChart chart;
        NumericUpDown nudThreshold, nudWindow, nudRepeat;
        ToggleSwitch tgToast, tgPopup, tgSound, tgLog, tgStartup, tgStartMin, tgMinTray, tgCloseTray;

        // state
        bool allowShow;
        bool exiting;
        bool loadingUi;
        bool alertActive;
        DateTime lastAlert = DateTime.MinValue;
        Status currentStatus = (Status)(-1);
        Icon trayIconCurrent;
        AlertForm alertForm;
        volatile string driverVersion;
        string lastPidKey = "";
        Snapshot lastSnap;

        public MainForm(bool startInTray, bool demo, EventWaitHandle showEvent)
        {
            this.showEvent = showEvent;
            settings = AppSettings.Load();

            using (var g = CreateGraphics()) Theme.Scale = g.DpiX / 96f;

            Text = Program.AppName;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.F(9f);
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Theme.S(780), Theme.S(680));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            int W = 780, M = 20;

            // ---- header
            lblTitle = new Label { Text = Program.AppName, Font = Theme.FSemi(17f), ForeColor = Theme.Text, BackColor = Color.Transparent, AutoSize = true, Location = P(M - 2, 12) };
            lblSub = new Label { Text = "Watching " + WriteMonitor.TargetExe, Font = Theme.F(9f), ForeColor = Theme.Muted, BackColor = Color.Transparent, AutoSize = true, Location = P(M, 52) };
            pill = new StatusPill { Location = P(W - M - 230, 24), Size = Sz(230, 34) };
            Controls.Add(lblTitle); Controls.Add(lblSub); Controls.Add(pill);

            // ---- stat cards
            int cw = (W - 2 * M - 3 * 12) / 4;
            cardRate = new StatCard("Write rate now", Theme.Lichen) { Location = P(M, 86), Size = Sz(cw, 108) };
            cardWindow = new StatCard("Last 5 minutes", Theme.Green) { Location = P(M + (cw + 12), 86), Size = Sz(cw, 108) };
            cardTotal = new StatCard("Since this app started", Theme.Clay) { Location = P(M + 2 * (cw + 12), 86), Size = Sz(cw, 108) };
            cardLog = new StatCard("nvlog.nvlgstg size", Theme.Sand) { Location = P(M + 3 * (cw + 12), 86), Size = Sz(W - 2 * M - 3 * (cw + 12), 108) };
            Controls.Add(cardRate); Controls.Add(cardWindow); Controls.Add(cardTotal); Controls.Add(cardLog);

            // ---- chart
            chart = new RateChart { Location = P(M, 206), Size = Sz(W - 2 * M, 176) };
            Controls.Add(chart);

            // ---- settings card
            var card = new Card { Location = P(M, 394), Size = Sz(W - 2 * M, 200) };
            Controls.Add(card);
            BuildSettings(card);

            // ---- footer
            var btnResmon = new FlatBtn("Resource Monitor", false) { Size = Sz(150, 34) };
            var btnLog = new FlatBtn("Open log", false) { Size = Sz(100, 34) };
            var btnTest = new FlatBtn("Test alert", true) { Size = Sz(110, 34) };
            btnTest.Location = P(W - M - 110, 606);
            btnLog.Location = P(W - M - 110 - 10 - 100, 606);
            btnResmon.Location = P(W - M - 110 - 10 - 100 - 10 - 150, 606);
            btnTest.Click += delegate { FireAlert(true); };
            btnLog.Click += delegate { OpenLog(); };
            btnResmon.Click += delegate { try { Process.Start("resmon.exe"); } catch { } };
            Controls.Add(btnResmon); Controls.Add(btnLog); Controls.Add(btnTest);

            lblFooter = new Label { Font = Theme.F(8f), ForeColor = Theme.Muted, BackColor = Color.Transparent, AutoSize = false, Location = P(M, 608), Size = Sz(W - 2 * M - 400, 30), TextAlign = ContentAlignment.MiddleLeft };
            Controls.Add(lblFooter);

            // ---- credit (bottom right)
            const string creditText = "By Grouwdi (twitch.tv/Grouwdi)";
            var credit = new LinkLabel
            {
                Text = creditText,
                Font = Theme.F(8.5f),
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = Theme.Muted,
                LinkColor = Theme.Clay,
                ActiveLinkColor = Theme.Red,
                VisitedLinkColor = Theme.Clay,
                LinkBehavior = LinkBehavior.HoverUnderline
            };
            credit.LinkArea = new LinkArea(creditText.IndexOf("twitch.tv"), "twitch.tv/Grouwdi".Length);
            credit.LinkClicked += delegate { try { Process.Start("https://twitch.tv/Grouwdi"); } catch { } };
            Controls.Add(credit);
            credit.Location = new Point(Theme.S(W - M) - credit.PreferredWidth, Theme.S(652));

            // ---- tray
            var menu = new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()), ShowImageMargin = false, Font = Theme.F(9.5f) };
            var miOpen = new ToolStripMenuItem("Open " + Program.AppName) { ForeColor = Theme.Text, Font = Theme.FSemi(9.5f) };
            var miTest = new ToolStripMenuItem("Test alert") { ForeColor = Theme.Text };
            var miExit = new ToolStripMenuItem("Exit") { ForeColor = Theme.Text };
            miOpen.Click += delegate { ShowFromTray(); };
            miTest.Click += delegate { FireAlert(true); };
            miExit.Click += delegate { ExitApp(); };
            menu.Items.Add(miOpen); menu.Items.Add(miTest); menu.Items.Add(new ToolStripSeparator()); menu.Items.Add(miExit);

            tray = new NotifyIcon { Text = Program.AppName, ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += delegate (object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowFromTray(); };
            tray.BalloonTipClicked += delegate { ShowFromTray(); };

            // ---- monitor
            monitor = new WriteMonitor(demo);
            if (demo) lblTitle.Text = Program.AppName + "  (demo data)";
            timer = new System.Windows.Forms.Timer { Interval = 2000 };
            timer.Tick += delegate { Tick(); };

            // ---- show handling
            bool hidden = startInTray && settings.StartMinimized;
            allowShow = !(hidden && settings.MinimizeToTray);
            if (hidden && !settings.MinimizeToTray) WindowState = FormWindowState.Minimized;

            var t = new Thread(() =>
            {
                while (true)
                {
                    showEvent.WaitOne();
                    try { BeginInvoke((MethodInvoker)ShowFromTray); } catch { return; }
                }
            });
            t.IsBackground = true;
            t.Start();

            if (settings.StartWithWindows) settings.ApplyStartup(); // keeps the path current if the exe was moved
            RefreshDriverVersionAsync();
            Tick();
            timer.Start();
        }

        static Point P(int x, int y) { return new Point(Theme.S(x), Theme.S(y)); }
        static Size Sz(int w, int h) { return new Size(Theme.S(w), Theme.S(h)); }

        // ------------------------------------------------------------------ settings UI
        void BuildSettings(Card card)
        {
            loadingUi = true;
            card.Controls.Add(new SectionLabel("Alert rule") { Location = P(20, 16) });

            int x = 20;
            x = AddLabel(card, "Alert when writes exceed", x, 42);
            nudThreshold = AddNud(card, x + 8, 38, 76, 1, 100000, settings.ThresholdMB); x += 8 + 76;
            x = AddLabel(card, "MB in", x + 8, 42);
            nudWindow = AddNud(card, x + 8, 38, 58, 1, 120, settings.WindowMinutes); x += 8 + 58;
            AddLabel(card, "min", x + 8, 42);

            x = 20;
            x = AddLabel(card, "Repeat the alert every", x, 78);
            nudRepeat = AddNud(card, x + 8, 74, 58, 1, 1440, settings.RepeatMinutes); x += 8 + 58;
            AddLabel(card, "min while it stays high", x + 8, 78);

            card.Controls.Add(new SectionLabel("Alert by") { Location = P(20, 116) });
            tgToast = AddToggle(card, "Windows notification", 20, 138, 180, settings.AlertToast);
            tgPopup = AddToggle(card, "Popup window", 210, 138, 160, settings.AlertPopup);
            tgSound = AddToggle(card, "Sound", 20, 166, 180, settings.AlertSound);
            tgLog = AddToggle(card, "Log file", 210, 166, 160, settings.AlertLog);

            card.Controls.Add(new Panel { BackColor = Theme.Border, Location = P(394, 18), Size = new Size(1, Theme.S(164)) });

            card.Controls.Add(new SectionLabel("Startup & tray") { Location = P(414, 16) });
            tgStartup = AddToggle(card, "Start with Windows", 414, 40, 300, settings.StartWithWindows);
            tgStartMin = AddToggle(card, "Start minimized when Windows starts", 414, 70, 300, settings.StartMinimized);
            tgMinTray = AddToggle(card, "Minimize to the system tray", 414, 100, 300, settings.MinimizeToTray);
            tgCloseTray = AddToggle(card, "Close button keeps it running in the tray", 414, 130, 300, settings.CloseToTray);

            EventHandler changed = delegate { SaveFromUi(); };
            nudThreshold.ValueChanged += changed; nudWindow.ValueChanged += changed; nudRepeat.ValueChanged += changed;
            foreach (var tg in new[] { tgToast, tgPopup, tgSound, tgLog, tgStartup, tgStartMin, tgMinTray, tgCloseTray })
                tg.CheckedChanged += changed;
            loadingUi = false;
        }

        int AddLabel(Control parent, string text, int x, int y)
        {
            var l = new Label { Text = text, Font = Theme.F(9.5f), ForeColor = Theme.Text, BackColor = Color.Transparent, AutoSize = true, Location = P(x, y) };
            parent.Controls.Add(l);
            return x + (int)Math.Ceiling(l.PreferredWidth / Theme.Scale);
        }

        NumericUpDown AddNud(Control parent, int x, int y, int w, int min, int max, int value)
        {
            var n = new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Max(min, Math.Min(max, value)),
                Location = P(x, y),
                Width = Theme.S(w),
                Font = Theme.F(10f),
                BackColor = Theme.Input,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = HorizontalAlignment.Center
            };
            parent.Controls.Add(n);
            return n;
        }

        ToggleSwitch AddToggle(Control parent, string text, int x, int y, int w, bool value)
        {
            var t = new ToggleSwitch(text) { Location = P(x, y), Width = Theme.S(w) };
            t.Checked = value;
            parent.Controls.Add(t);
            return t;
        }

        void SaveFromUi()
        {
            if (loadingUi) return;
            bool startupChanged = settings.StartWithWindows != tgStartup.Checked || settings.StartMinimized != tgStartMin.Checked;
            settings.ThresholdMB = (int)nudThreshold.Value;
            settings.WindowMinutes = (int)nudWindow.Value;
            settings.RepeatMinutes = (int)nudRepeat.Value;
            settings.AlertToast = tgToast.Checked;
            settings.AlertPopup = tgPopup.Checked;
            settings.AlertSound = tgSound.Checked;
            settings.AlertLog = tgLog.Checked;
            settings.StartWithWindows = tgStartup.Checked;
            settings.StartMinimized = tgStartMin.Checked;
            settings.MinimizeToTray = tgMinTray.Checked;
            settings.CloseToTray = tgCloseTray.Checked;
            settings.Save();
            if (startupChanged)
            {
                string err = settings.ApplyStartup();
                if (err != null) MessageBox.Show(this, "Couldn't update the Windows startup entry:\n" + err, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            if (lastSnap != null) UpdateUi(lastSnap);
        }

        // ------------------------------------------------------------------ monitoring
        TimeSpan WindowSpan { get { return TimeSpan.FromMinutes(settings.WindowMinutes); } }
        long ThresholdBytes { get { return (long)settings.ThresholdMB * 1024 * 1024; } }

        void Tick()
        {
            Snapshot snap;
            try { snap = monitor.Sample(WindowSpan); }
            catch (Exception ex) { snap = new Snapshot { Error = "Monitoring error: " + ex.Message }; }
            lastSnap = snap;

            // Driver updates restart the container service, so refresh the driver version when its PIDs change.
            string pidKey = string.Join(",", new System.Collections.Generic.List<int>(snap.Pids).ConvertAll(p => p.ToString()).ToArray());
            if (pidKey != lastPidKey) { lastPidKey = pidKey; if (pidKey.Length > 0) RefreshDriverVersionAsync(); }

            if (snap.Running && snap.WindowBytes >= ThresholdBytes)
            {
                if (!alertActive || DateTime.UtcNow - lastAlert >= TimeSpan.FromMinutes(settings.RepeatMinutes))
                {
                    alertActive = true;
                    lastAlert = DateTime.UtcNow;
                    FireAlert(false);
                }
            }
            else if (alertActive && snap.WindowBytes < ThresholdBytes / 2)
            {
                alertActive = false;
                if (settings.AlertLog) WriteLog("Back to normal: " + Theme.Bytes(snap.WindowBytes) + " in the last " + settings.WindowMinutes + " min.");
            }

            UpdateUi(snap);
        }

        Status ComputeStatus(Snapshot s)
        {
            if (!s.Running) return Status.NotRunning;
            double ratio = (double)s.WindowBytes / ThresholdBytes;
            if (ratio >= 1) return Status.Alert;
            if (ratio >= 0.5) return Status.Elevated;
            return Status.Normal;
        }

        void UpdateUi(Snapshot s)
        {
            Status st = ComputeStatus(s);
            Color sc = Theme.StatusColor(st);
            string pillText;
            switch (st)
            {
                case Status.Normal: pillText = "Normal"; break;
                case Status.Elevated: pillText = "Elevated writes"; break;
                case Status.Alert: pillText = "Excessive writes!"; break;
                default: pillText = s.Error != null ? "Access denied" : "NVIDIA process not found"; break;
            }
            pill.Set(st, pillText);

            double ratio = (double)s.WindowBytes / ThresholdBytes;
            cardWindow.Title = "Last " + settings.WindowMinutes + (settings.WindowMinutes == 1 ? " minute" : " minutes");
            cardRate.Set(s.Running ? Theme.Rate(s.RateBps) : "—",
                s.Running ? s.Instances + (s.Instances == 1 ? " process" : " processes") + " watched" : "Not running",
                Theme.Lichen, -1, sc);
            cardWindow.Set(s.Running ? Theme.Bytes(s.WindowBytes) : "—",
                "of " + settings.ThresholdMB + " MB alert limit (" + Math.Min(999, (int)(ratio * 100)) + "%)",
                st == Status.Alert ? Theme.Red : (st == Status.Elevated ? Theme.Amber : Theme.Green),
                s.Running ? (float)Math.Min(1.0, ratio) : 0f, sc);
            cardTotal.Set(Theme.Bytes(s.TotalBytes), "Started " + startedAt.ToString("h:mm tt"), Theme.Clay, -1, sc);

            long log = WriteMonitor.NvlogSize();
            cardLog.Set(log >= 0 ? Theme.Bytes(log) : "—", log == -1 ? "File not present" : (log == -2 ? "Can't read file" : @"In ProgramData\NVIDIA Corporation"), Theme.Sand, -1, sc);

            chart.SetData(monitor.RateHistory, WindowSpan, ThresholdBytes / WindowSpan.TotalSeconds, st == Status.Alert ? Theme.Red : (st == Status.Elevated ? Theme.Amber : Theme.Green));

            // Header + footer text
            string sub = "Watching " + WriteMonitor.TargetExe;
            if (driverVersion != null) sub += "   ·   NVIDIA driver " + driverVersion;
            lblSub.Text = sub;
            lblFooter.Text = s.Error ?? ("Source: " + s.Source + "  ·  sampling every 2 s  ·  v" + Program.AppVersion);
            lblFooter.ForeColor = s.Error != null ? Theme.Amber : Theme.Muted;

            if (st != currentStatus)
            {
                currentStatus = st;
                var old = trayIconCurrent;
                trayIconCurrent = Theme.MakeStatusIcon(st, Math.Max(16, SystemInformation.SmallIconSize.Width * 2));
                tray.Icon = trayIconCurrent;
                if (old != null) old.Dispose();
            }
            string tip = Program.AppName + " — " + pillText;
            if (s.Running) tip += "\n" + Theme.Bytes(s.WindowBytes) + " in " + settings.WindowMinutes + " min";
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        readonly DateTime startedAt = DateTime.Now;

        // ------------------------------------------------------------------ alerts
        void FireAlert(bool test)
        {
            Snapshot s = lastSnap ?? new Snapshot();
            string title = test ? "Test alert" : "High SSD write activity";
            string shortText = test
                ? "This is how " + Program.AppName + " will alert you. Currently " + Theme.Bytes(s.WindowBytes) + " in " + settings.WindowMinutes + " min."
                : WriteMonitor.TargetExe + " wrote " + Theme.Bytes(s.WindowBytes) + " in " + settings.WindowMinutes + " min (limit " + settings.ThresholdMB + " MB). Now " + Theme.Rate(s.RateBps) + ".";

            long log = WriteMonitor.NvlogSize();
            string body = (test ? "This is a test of the alert. In a real alert, this says how much " : "")
                + (test ? WriteMonitor.TargetExe + " wrote. Right now: " : WriteMonitor.TargetExe + " wrote ")
                + Theme.Bytes(s.WindowBytes) + " in the last " + settings.WindowMinutes + " minutes"
                + (test ? "." : ", above your " + settings.ThresholdMB + " MB limit.")
                + "\n\nCurrent rate: " + Theme.Rate(s.RateBps)
                + "      nvlog.nvlgstg: " + (log >= 0 ? Theme.Bytes(log) : "not present")
                + (driverVersion != null ? "      Driver: " + driverVersion : "")
                + (test ? "" : "\n\nCheck Resource Monitor's Disk tab for writes to nvlog.nvlgstg.");

            if (settings.AlertLog)
                WriteLog((test ? "TEST " : "ALERT ") + Theme.Bytes(s.WindowBytes) + " in " + settings.WindowMinutes + " min (limit " + settings.ThresholdMB + " MB), rate " + Theme.Rate(s.RateBps)
                    + ", nvlog " + (log >= 0 ? Theme.Bytes(log) : "n/a") + (driverVersion != null ? ", driver " + driverVersion : ""));
            if (settings.AlertSound)
                PlayVoice();
            if (settings.AlertToast)
                try { tray.ShowBalloonTip(10000, title, shortText, ToolTipIcon.Warning); } catch { }
            if (settings.AlertPopup)
            {
                if (alertForm == null || alertForm.IsDisposed)
                {
                    alertForm = new AlertForm();
                    alertForm.FormClosed += delegate { alertForm = null; };
                }
                alertForm.SetMessage(test ? "Test alert" : "High SSD write activity", body);
                if (!alertForm.Visible) alertForm.Show();
                alertForm.WindowState = FormWindowState.Normal;
                alertForm.Activate();
            }
            if (test && !settings.AlertToast && !settings.AlertPopup && !settings.AlertSound && !settings.AlertLog)
                MessageBox.Show(this, "All alert types are turned off, so nothing would notify you.", Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        SoundPlayer voicePlayer;

        /// <summary>Plays the embedded "Excessive writes" voice clip; falls back to the Windows Exclamation sound.</summary>
        void PlayVoice()
        {
            try
            {
                if (voicePlayer == null)
                {
                    var stream = typeof(MainForm).Assembly.GetManifestResourceStream("alert_voice.wav");
                    if (stream == null) throw new InvalidOperationException("voice clip missing");
                    voicePlayer = new SoundPlayer(stream);
                    voicePlayer.Load();
                }
                voicePlayer.Play();
            }
            catch
            {
                try { SystemSounds.Exclamation.Play(); } catch { }
            }
        }

        void WriteLog(string line)
        {
            try
            {
                Directory.CreateDirectory(AppSettings.Dir);
                File.AppendAllText(AppSettings.LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + line + Environment.NewLine);
            }
            catch { }
        }

        void OpenLog()
        {
            try
            {
                if (!File.Exists(AppSettings.LogPath)) WriteLog("Log created.");
                Process.Start("notepad.exe", "\"" + AppSettings.LogPath + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't open the log:\n" + ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ------------------------------------------------------------------ driver version
        void RefreshDriverVersionAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                // Picked up by the UI on the next 2-second tick.
                string v = QueryDriverVersion();
                if (v != null) driverVersion = v;
            });
        }

        /// <summary>Converts Windows' driver version (e.g. 32.0.16.2140) to NVIDIA's (621.40).</summary>
        static string QueryDriverVersion()
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion FROM Win32_VideoController"))
                {
                    foreach (ManagementObject mo in searcher.Get())
                    {
                        string name = Convert.ToString(mo["Name"]) ?? "";
                        if (name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        string digits = (Convert.ToString(mo["DriverVersion"]) ?? "").Replace(".", "");
                        if (digits.Length < 5) continue;
                        string d = digits.Substring(digits.Length - 5);
                        return d.Substring(0, 3) + "." + d.Substring(3);
                    }
                }
            }
            catch { }
            return null;
        }

        // ------------------------------------------------------------------ window / tray behavior
        protected override void SetVisibleCore(bool value)
        {
            if (!allowShow)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Theme.PaintBackdrop(e.Graphics, ClientRectangle);
        }

        void ShowFromTray()
        {
            allowShow = true;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && settings != null && settings.MinimizeToTray)
            {
                Hide();
                WindowState = FormWindowState.Normal;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing && settings.CloseToTray)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            tray.Visible = false;
            tray.Dispose();
            base.OnFormClosed(e);
        }

        void ExitApp()
        {
            exiting = true;
            if (alertForm != null && !alertForm.IsDisposed) alertForm.Close();
            Close();
        }
    }
}
