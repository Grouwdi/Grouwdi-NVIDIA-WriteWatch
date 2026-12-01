using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace NvWriteWatch
{
    /// <summary>Always-on-top alert window that stays until dismissed.</summary>
    class AlertForm : Form
    {
        readonly Label lblTitle, lblBody, lblTime;

        public AlertForm()
        {
            Text = Program.AppName + " — Alert";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ShowInTaskbar = true;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            ClientSize = new Size(Theme.S(470), Theme.S(232));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var accent = new Panel { BackColor = Theme.Red, Location = new Point(0, 0), Size = new Size(Theme.S(5), ClientSize.Height) };
            Controls.Add(accent);

            lblTitle = new Label
            {
                Text = "High SSD write activity",
                Font = Theme.FSemi(14f),
                ForeColor = Theme.Red,
                BackColor = Theme.Bg,
                AutoSize = true,
                Location = new Point(Theme.S(24), Theme.S(18))
            };
            Controls.Add(lblTitle);

            lblBody = new Label
            {
                Font = Theme.F(10f),
                ForeColor = Theme.Text,
                BackColor = Theme.Bg,
                Location = new Point(Theme.S(25), Theme.S(56)),
                Size = new Size(ClientSize.Width - Theme.S(45), Theme.S(96))
            };
            Controls.Add(lblBody);

            lblTime = new Label
            {
                Font = Theme.F(8.5f),
                ForeColor = Theme.Muted,
                BackColor = Theme.Bg,
                AutoSize = true,
                Location = new Point(Theme.S(25), Theme.S(156))
            };
            Controls.Add(lblTime);

            var btnDismiss = new FlatBtn("Dismiss", true) { Width = Theme.S(110) };
            btnDismiss.Location = new Point(ClientSize.Width - Theme.S(20) - btnDismiss.Width, ClientSize.Height - Theme.S(20) - btnDismiss.Height);
            btnDismiss.Click += delegate { Close(); };
            Controls.Add(btnDismiss);

            var btnResmon = new FlatBtn("Open Resource Monitor", false) { Width = Theme.S(190) };
            btnResmon.Location = new Point(btnDismiss.Left - Theme.S(10) - btnResmon.Width, btnDismiss.Top);
            btnResmon.Click += delegate { try { Process.Start("resmon.exe"); } catch { } };
            Controls.Add(btnResmon);

            AcceptButton = btnDismiss;
        }

        public void SetMessage(string title, string body)
        {
            lblTitle.Text = title;
            lblBody.Text = body;
            lblTime.Text = "Last alert: " + DateTime.Now.ToString("ddd MMM d, h:mm:ss tt");
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
        }
    }
}
