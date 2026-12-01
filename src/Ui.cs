using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace NvWriteWatch
{
    static class Theme
    {
        public static float Scale = 1f;
        public static int S(float v) { return (int)Math.Round(v * Scale); }

        // Light earth palette: linen and pale-sage backgrounds, warm parchment cards, dark-brown text,
        // moss / ochre / terracotta status, plus lichen, clay and sand accents (deepened to read on light).
        public static readonly Color Bg = Color.FromArgb(0xF4, 0xED, 0xE1);       // linen
        public static readonly Color Bg2 = Color.FromArgb(0xE7, 0xEA, 0xD9);      // pale sage (gradient end)
        public static readonly Color Card = Color.FromArgb(0xFD, 0xFA, 0xF4);     // parchment
        public static readonly Color Card2 = Color.FromArgb(0xF7, 0xF1, 0xE6);    // parchment, slightly warmer
        public static readonly Color Input = Color.FromArgb(0xF3, 0xEC, 0xE0);
        public static readonly Color Border = Color.FromArgb(0xDF, 0xD3, 0xC0);
        public static readonly Color Text = Color.FromArgb(0x3B, 0x2F, 0x25);     // bark brown
        public static readonly Color Muted = Color.FromArgb(0x84, 0x74, 0x61);    // taupe
        public static readonly Color Faint = Color.FromArgb(0xE6, 0xDC, 0xCB);
        public static readonly Color Green = Color.FromArgb(0x63, 0x8F, 0x3E);    // moss
        public static readonly Color Amber = Color.FromArgb(0xB9, 0x7A, 0x1E);    // ochre
        public static readonly Color Red = Color.FromArgb(0xB9, 0x4E, 0x2E);      // terracotta
        public static readonly Color Gray = Color.FromArgb(0x9A, 0x8D, 0x7C);     // stone
        public static readonly Color Lichen = Color.FromArgb(0x4D, 0x84, 0x7A);   // sage-teal
        public static readonly Color Clay = Color.FromArgb(0xA8, 0x63, 0x3B);     // clay
        public static readonly Color Sand = Color.FromArgb(0xA8, 0x86, 0x4E);     // sand / wheat

        public const string FontFamily = "Segoe UI";
        public const string FontFamilySemi = "Segoe UI Semibold";

        public static Font F(float pt) { return new Font(FontFamily, pt, FontStyle.Regular); }
        public static Font FSemi(float pt) { return new Font(FontFamilySemi, pt, FontStyle.Regular); }
        public static Font FBold(float pt) { return new Font(FontFamily, pt, FontStyle.Bold); }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = radius * 2;
            if (d > r.Height) d = r.Height;
            if (d > r.Width) d = r.Width;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static void DrawCard(Graphics g, Rectangle bounds)
        {
            DrawCard(g, bounds, Color.Empty);
        }

        public static void DrawCard(Graphics g, Rectangle bounds, Color accent)
        {
            var r = new RectangleF(0.5f, 0.5f, bounds.Width - 1.5f, bounds.Height - 1.5f);
            using (var path = Round(r, S(10)))
            using (var fill = new LinearGradientBrush(new PointF(0, 0), new PointF(0, bounds.Height + 1), Card, Card2))
            using (var pen = new Pen(Border, 1f))
            {
                g.FillPath(fill, path);
                if (!accent.IsEmpty)
                {
                    // soft colored glow along the top edge
                    var oldClip = g.Clip;
                    g.SetClip(path);
                    var band = new RectangleF(0, 0, bounds.Width, S(34));
                    using (var glow = new LinearGradientBrush(band, Color.FromArgb(46, accent), Color.FromArgb(0, accent), LinearGradientMode.Vertical))
                        g.FillRectangle(glow, band);
                    using (var stripe = new LinearGradientBrush(new RectangleF(0, 0, bounds.Width, S(3)), accent, Color.FromArgb(60, accent), LinearGradientMode.Horizontal))
                        g.FillRectangle(stripe, 0, 0, bounds.Width, S(3));
                    g.Clip = oldClip;
                }
                g.DrawPath(pen, path);
            }
        }

        /// <summary>Diagonal espresso-to-olive window background.</summary>
        public static void PaintBackdrop(Graphics g, Rectangle r)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var b = new LinearGradientBrush(r, Bg, Bg2, 35f))
                g.FillRectangle(b, r);
        }

        public static string Bytes(double b)
        {
            const double KB = 1024, MB = KB * 1024, GB = MB * 1024;
            if (b < 0) return "—";
            if (b < MB) return (b / KB).ToString(b < 10 * KB ? "0.0" : "0") + " KB";
            if (b < GB) return (b / MB).ToString(b < 100 * MB ? "0.0" : "0") + " MB";
            return (b / GB).ToString("0.00") + " GB";
        }

        public static string Rate(double bps)
        {
            return Bytes(bps) + "/s";
        }

        public static Color StatusColor(Status s)
        {
            switch (s)
            {
                case Status.Normal: return Green;
                case Status.Elevated: return Amber;
                case Status.Alert: return Red;
                default: return Gray;
            }
        }

        /// <summary>Tray / window icon: dark rounded tile with a status-colored dot.</summary>
        public static Icon MakeStatusIcon(Status s, int size)
        {
            using (var bmp = new Bitmap(size, size))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var path = Round(new RectangleF(0, 0, size - 1, size - 1), size * 0.22f))
                    using (var b = new SolidBrush(Color.FromArgb(0x2B, 0x23, 0x1C)))
                        g.FillPath(b, path);
                    float d = size * 0.52f, o = (size - d) / 2f;
                    using (var b = new SolidBrush(StatusColor(s)))
                        g.FillEllipse(b, o, o, d, d);
                }
                IntPtr h = bmp.GetHicon();
                Icon tmp = Icon.FromHandle(h);
                Icon copy = (Icon)tmp.Clone();
                tmp.Dispose();
                try { Native.DestroyIcon(h); } catch { }
                return copy;
            }
        }
    }

    enum Status { NotRunning, Normal, Elevated, Alert }

    /// <summary>Double-buffered rounded card container.</summary>
    class Card : Panel
    {
        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Smooth(e.Graphics);
            Theme.DrawCard(e.Graphics, ClientRectangle);
        }
    }

    /// <summary>Small uppercase section heading inside a card.</summary>
    class SectionLabel : Label
    {
        public SectionLabel(string text)
        {
            Text = text.ToUpperInvariant();
            Font = Theme.FBold(7.5f);
            ForeColor = Theme.Sand;
            BackColor = Color.Transparent;
            AutoSize = true;
            UseMnemonic = false;
        }
    }

    class StatCard : Control
    {
        string title = "", value = "—", sub = "";
        float progress = -1;
        Color accent = Theme.Text;
        Color progressColor = Theme.Green;
        readonly Font fTitle = Theme.F(8.5f), fValue = Theme.FSemi(17f), fSub = Theme.F(8.5f);

        readonly Color stripe;

        public StatCard(string title, Color stripe)
        {
            this.title = title;
            this.stripe = stripe;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public string Title
        {
            set { if (title != value) { title = value; Invalidate(); } }
        }

        public void Set(string value, string sub, Color accent, float progress, Color progressColor)
        {
            if (this.value == value && this.sub == sub && this.accent == accent && this.progress == progress && this.progressColor == progressColor) return;
            this.value = value; this.sub = sub; this.accent = accent; this.progress = progress; this.progressColor = progressColor;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            Theme.DrawCard(g, ClientRectangle, stripe);
            int pad = Theme.S(14);
            using (var b = new SolidBrush(Theme.Muted)) g.DrawString(title, fTitle, b, pad, Theme.S(11));
            using (var b = new SolidBrush(accent)) g.DrawString(value, fValue, b, pad - Theme.S(2), Theme.S(30));
            using (var b = new SolidBrush(Theme.Muted))
            {
                var r = new RectangleF(pad, Theme.S(66), Width - pad * 2, Theme.S(18));
                using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    g.DrawString(sub, fSub, b, r, sf);
            }
            if (progress >= 0)
            {
                var track = new RectangleF(pad, Height - Theme.S(16), Width - pad * 2, Theme.S(5));
                using (var path = Theme.Round(track, track.Height / 2))
                using (var b = new SolidBrush(Theme.Faint)) g.FillPath(b, path);
                float w = Math.Max(track.Height, track.Width * Math.Min(1f, progress));
                if (progress > 0)
                {
                    using (var path = Theme.Round(new RectangleF(track.X, track.Y, w, track.Height), track.Height / 2))
                    using (var b = new SolidBrush(progressColor)) g.FillPath(b, path);
                }
            }
        }
    }

    class StatusPill : Control
    {
        Status status = Status.NotRunning;
        string text = "Starting…";
        readonly Font font = Theme.FSemi(9.5f);

        public StatusPill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public void Set(Status s, string t)
        {
            if (s == status && t == text) return;
            status = s; text = t; Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            Color c = Theme.StatusColor(status);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.Round(r, r.Height / 2))
            using (var fill = new SolidBrush(Color.FromArgb(38, c)))
            using (var pen = new Pen(Color.FromArgb(110, c), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            float d = Theme.S(9);
            float x = Theme.S(14);
            using (var b = new SolidBrush(c)) g.FillEllipse(b, x, (Height - d) / 2f, d, d);
            var tr = new RectangleF(x + d + Theme.S(8), 0, Width - x - d - Theme.S(16), Height);
            using (var b = new SolidBrush(Theme.Text))
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(text, font, b, tr, sf);
        }
    }

    /// <summary>Line chart of write rate over the alert window, with the threshold's average rate dashed.</summary>
    class RateChart : Control
    {
        List<KeyValuePair<DateTime, double>> points = new List<KeyValuePair<DateTime, double>>();
        TimeSpan span = TimeSpan.FromMinutes(5);
        double thresholdRate;
        Color lineColor = Theme.Green;
        readonly Font fTitle = Theme.FSemi(9.5f), fAxis = Theme.F(7.5f);

        public RateChart()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public void SetData(List<KeyValuePair<DateTime, double>> pts, TimeSpan span, double thresholdRate, Color color)
        {
            points = new List<KeyValuePair<DateTime, double>>(pts);
            this.span = span;
            this.thresholdRate = thresholdRate;
            lineColor = color;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            Theme.DrawCard(g, ClientRectangle, lineColor);

            int pad = Theme.S(14);
            using (var b = new SolidBrush(Theme.Text))
                g.DrawString("Write rate", fTitle, b, pad, Theme.S(10));
            using (var b = new SolidBrush(Theme.Muted))
            {
                string right = "last " + (int)span.TotalMinutes + " min   ·   dashed line = alert level";
                var sz = g.MeasureString(right, fAxis);
                g.DrawString(right, fAxis, b, Width - pad - sz.Width, Theme.S(13));
            }

            var plot = new RectangleF(Theme.S(66), Theme.S(38), Width - Theme.S(66) - pad, Height - Theme.S(38) - Theme.S(26));
            double max = Math.Max(thresholdRate * 1.6, 64 * 1024);
            foreach (var p in points) if (p.Value > max) max = p.Value;
            // round the axis up to a tidy value (1 / 2 / 2.5 / 5 x 10^n of KB/s or MB/s)
            double unit = max * 1.1 >= 1024 * 1024 ? 1024 * 1024 : 1024;
            double step = max * 1.1 / 3 / unit;
            double mag = Math.Pow(10, Math.Floor(Math.Log10(step)));
            double n = step / mag;
            double nice = n <= 1 ? 1 : n <= 2 ? 2 : n <= 2.5 ? 2.5 : n <= 5 ? 5 : 10;
            max = nice * mag * unit * 3;

            // grid + y labels
            using (var grid = new Pen(Theme.Faint, 1f) { DashStyle = DashStyle.Dot })
            using (var lb = new SolidBrush(Theme.Muted))
            {
                for (int i = 0; i <= 3; i++)
                {
                    float y = plot.Bottom - plot.Height * i / 3f;
                    g.DrawLine(grid, plot.Left, y, plot.Right, y);
                    string lab = Theme.Rate(max * i / 3.0);
                    var sz = g.MeasureString(lab, fAxis);
                    g.DrawString(lab, fAxis, lb, plot.Left - sz.Width - Theme.S(6), y - sz.Height / 2);
                }
                g.DrawString("-" + (int)span.TotalMinutes + " min", fAxis, lb, plot.Left - Theme.S(2), plot.Bottom + Theme.S(5));
                var nowSz = g.MeasureString("now", fAxis);
                g.DrawString("now", fAxis, lb, plot.Right - nowSz.Width, plot.Bottom + Theme.S(5));
            }

            // threshold-average line
            if (thresholdRate > 0)
            {
                float ty = (float)(plot.Bottom - plot.Height * (thresholdRate / max));
                using (var pen = new Pen(Color.FromArgb(170, Theme.Red), 1.2f) { DashStyle = DashStyle.Dash })
                    g.DrawLine(pen, plot.Left, ty, plot.Right, ty);
            }

            if (points.Count < 2)
            {
                using (var b = new SolidBrush(Theme.Muted))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("Collecting data…", fAxis, b, plot, sf);
                return;
            }

            DateTime end = points[points.Count - 1].Key;
            var pts = new List<PointF>();
            foreach (var p in points)
            {
                double age = (end - p.Key).TotalSeconds;
                float x = (float)(plot.Right - plot.Width * (age / span.TotalSeconds));
                float y = (float)(plot.Bottom - plot.Height * (p.Value / max));
                pts.Add(new PointF(Math.Max(plot.Left, x), y));
            }

            using (var area = new GraphicsPath())
            {
                area.AddLine(pts[0].X, plot.Bottom, pts[0].X, pts[0].Y);
                area.AddLines(pts.ToArray());
                area.AddLine(pts[pts.Count - 1].X, pts[pts.Count - 1].Y, pts[pts.Count - 1].X, plot.Bottom);
                area.CloseFigure();
                using (var b = new LinearGradientBrush(new PointF(0, plot.Top), new PointF(0, plot.Bottom + 1),
                    Color.FromArgb(70, lineColor), Color.FromArgb(0, lineColor)))
                    g.FillPath(b, area);
            }
            using (var pen = new Pen(lineColor, Theme.S(2)) { LineJoin = LineJoin.Round })
                g.DrawLines(pen, pts.ToArray());
            var lastPt = pts[pts.Count - 1];
            float r = Theme.S(3.5f);
            using (var b = new SolidBrush(lineColor)) g.FillEllipse(b, lastPt.X - r, lastPt.Y - r, r * 2, r * 2);
        }
    }

    /// <summary>Pill-style on/off switch with a label.</summary>
    class ToggleSwitch : Control
    {
        bool isChecked;
        bool hover;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return isChecked; }
            set { if (isChecked == value) return; isChecked = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
        }

        public ToggleSwitch(string text)
        {
            Text = text;
            Font = Theme.F(9.5f);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = Theme.S(24);
        }

        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            float tw = Theme.S(34), th = Theme.S(18);
            var track = new RectangleF(1, (Height - th) / 2f, tw, th);
            Color trackColor = isChecked ? Theme.Green : (hover ? Color.FromArgb(0xD2, 0xC4, 0xAE) : Theme.Faint);
            using (var path = Theme.Round(track, th / 2))
            using (var b = new SolidBrush(trackColor)) g.FillPath(b, path);
            float kd = th - Theme.S(6);
            float kx = isChecked ? track.Right - kd - Theme.S(3) : track.X + Theme.S(3);
            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, kx, track.Y + Theme.S(3), kd, kd);
            using (var b = new SolidBrush(Theme.Text))
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(Text, Font, b, new RectangleF(tw + Theme.S(10), 0, Width - tw - Theme.S(10), Height), sf);
        }
    }

    class FlatBtn : Button
    {
        public FlatBtn(string text, bool primary)
        {
            Text = text;
            FlatStyle = FlatStyle.Flat;
            Font = Theme.FSemi(9f);
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
            if (primary)
            {
                BackColor = Theme.Green;
                ForeColor = Color.White;
                FlatAppearance.BorderColor = Theme.Green;
                FlatAppearance.MouseOverBackColor = Color.FromArgb(0x74, 0xA0, 0x4D);
                FlatAppearance.MouseDownBackColor = Color.FromArgb(0x52, 0x7A, 0x31);
            }
            else
            {
                BackColor = Theme.Input;
                ForeColor = Theme.Text;
                FlatAppearance.BorderColor = Theme.Border;
                FlatAppearance.MouseOverBackColor = Color.FromArgb(0xEA, 0xE0, 0xCF);
                FlatAppearance.MouseDownBackColor = Color.FromArgb(0xDF, 0xD2, 0xBD);
            }
            FlatAppearance.BorderSize = 1;
            Height = Theme.S(34);
        }
    }

    /// <summary>Dark colors for the tray icon's right-click menu.</summary>
    class DarkMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Theme.Input; } }
        public override Color MenuItemSelected { get { return Theme.Input; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Border; } }
    }
}
