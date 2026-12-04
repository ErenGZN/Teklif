using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>
    /// "Görev Ofisleri": her görev bir ofis, çalışanlar görevi temsil eden küçük ajanlardır.
    /// Sağlıklı çalışıyorsa çalışanlar işini yapar (veri paketleri sunucuya akar); hata olunca ofiste alarm yanar ve çalışma durur.
    /// </summary>
    public class OfficeView : UserControl
    {
        FlowLayoutPanel flow;
        System.Windows.Forms.Timer anim, poll;
        readonly List<OfficeControl> offices = new List<OfficeControl>();

        public OfficeView()
        {
            Dock = DockStyle.Fill;
            var head = new Label { Dock = DockStyle.Top, Height = 44, Text = "  🏢  Görev Ofisleri — her görev bir ofis; çalışanlar görevi temsil eder", Font = Theme.Title, Padding = new Padding(0, 8, 0, 0) };
            flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(12) };
            Controls.Add(flow); Controls.Add(head);
            Build();

            anim = new System.Windows.Forms.Timer { Interval = 40 };
            anim.Tick += (s, e) => { foreach (var o in offices) o.Tick(); };
            poll = new System.Windows.Forms.Timer { Interval = 1500 };
            poll.Tick += (s, e) => Poll();
            anim.Start(); poll.Start();
            App.Changed += OnChanged;
            Disposed += (s, e) => { anim.Stop(); poll.Stop(); App.Changed -= OnChanged; };
            Theme.Apply(this);
            Poll();
        }

        void OnChanged(string why) { if (IsDisposed) return; if (why == "taskstatus") Poll(); else if (why == "theme") Theme.Apply(this); }

        void Build()
        {
            flow.Controls.Clear(); offices.Clear();
            foreach (var t in App.Settings.Tasks)
            {
                var o = new OfficeControl(t) { Margin = new Padding(8) };
                offices.Add(o); flow.Controls.Add(o);
            }
            if (offices.Count == 0) flow.Controls.Add(new Label { Text = "Henüz görev yok. Ayarlar > Görevler bölümünden görev ekleyin.", AutoSize = true, Tag = "sub" });
        }

        void Poll()
        {
            var st = TaskMonitor.Load();
            foreach (var o in offices) { TaskStatus s; o.Status = st.TryGetValue(o.Task.Id, out s) ? s : null; }
        }
    }

    class OfficeControl : Control
    {
        public readonly TaskItem Task;
        public TaskStatus Status;
        double t;
        readonly Random rnd = new Random();

        public OfficeControl(TaskItem task)
        {
            Task = task; Size = new Size(340, 235);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }
        public void Tick() { t += 0.04; Invalidate(); }

        enum St { Disabled, Waiting, Healthy, Running, Overdue, Error }

        St State()
        {
            if (!Task.Enabled) return St.Disabled;
            var s = Status;
            if (s == null) return St.Waiting;
            if (s.Running) return St.Running;
            if (!s.Ok) return St.Error;
            if (s.LastRun > 0)
            {
                var age = DateTime.Now - new DateTime(s.LastRun);
                if (age > TimeSpan.FromTicks(TaskMonitor.Interval(Task).Ticks * 5 / 2) + TimeSpan.FromMinutes(5)) return St.Overdue;
                return St.Healthy;
            }
            return St.Waiting;
        }

        string[] Glyphs()
        {
            switch (Task.Job)
            {
                case "Kurlar": return new[] { "$", "€", "£", "₺" };
                case "Maliyet": return new[] { "₺", "⚙" };
                case "Maliyetler": return new[] { "%", "₺" };
                case "Calisma": return new[] { "⚙", "≡" };
                case "Urunler": return new[] { "▣", "▤" };
                default: return new[] { "$", "⚙", "▣", "₺" };
            }
        }

        const int LW = 340, LH = 235;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var p = Theme.P; var st = State();
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent != null ? Parent.BackColor : p.Back);
            float zoom = ClientSize.Width / (float)LW; g.ScaleTransform(zoom, zoom);   // çizim 340x235 mantıksal alanda, gerçek boyuta ölçeklenir

            bool err = st == St.Error, warn = st == St.Overdue, off = st == St.Disabled;
            bool working = st == St.Healthy || st == St.Running;
            double speed = st == St.Running ? 2.2 : 1.0;
            Color cardC = err ? Theme.Blend(Color.FromArgb(220, 60, 60), p.Card, 0.12f) : warn ? Theme.Blend(Color.FromArgb(235, 170, 40), p.Card, 0.14f) : p.Card;
            var card = new RectangleF(1, 1, LW - 3, LH - 3);
            using (var gp = Theme.Round(card, 14))
            {
                using (var b = new SolidBrush(cardC)) g.FillPath(b, gp);
                bool flash = err && ((int)(t * 4) % 2 == 0);
                using (var pen = new Pen(err ? (flash ? Color.Red : Color.FromArgb(150, 60, 60)) : warn ? Color.Orange : p.Border, err ? 2.5f : 1f)) g.DrawPath(pen, gp);
            }

            // ---- başlık + durum
            using (var f = new Font("Segoe UI Semibold", 10f)) using (var b = new SolidBrush(p.Text))
                g.DrawString(Task.Name, f, b, 12, 8);
            string chip; Color chipC;
            switch (st)
            {
                case St.Running: chip = "● Çalışıyor"; chipC = Color.FromArgb(40, 150, 90); break;
                case St.Healthy: chip = "✔ Sağlıklı"; chipC = Color.FromArgb(40, 150, 90); break;
                case St.Error: chip = "✖ Hata — durdu"; chipC = Color.FromArgb(210, 50, 50); break;
                case St.Overdue: chip = "⏰ Gecikti"; chipC = Color.FromArgb(220, 150, 20); break;
                case St.Disabled: chip = "💤 Kapalı"; chipC = p.Sub; break;
                default: chip = "⏳ Bekliyor"; chipC = p.Sub; break;
            }
            using (var f = new Font("Segoe UI", 8.5f, FontStyle.Bold)) using (var b = new SolidBrush(chipC))
            { var sz = g.MeasureString(chip, f); g.DrawString(chip, f, b, LW - sz.Width - 12, 10); }

            // ---- oda: arka duvar, pencere, saat
            var wall = new RectangleF(12, 34, LW - 24, 118);
            using (var b = new SolidBrush(off ? Theme.Blend(p.Text, p.Card, 0.10f) : Theme.Blend(p.Accent, p.Card, 0.10f))) g.FillRectangle(b, wall);
            var win = new RectangleF(22, 44, 46, 38);
            using (var b = new LinearGradientBrush(win, off ? Color.FromArgb(40, 50, 70) : Color.FromArgb(150, 205, 240), off ? Color.FromArgb(20, 25, 40) : Color.FromArgb(220, 240, 252), 90f)) g.FillRectangle(b, win);
            using (var pen = new Pen(p.Border, 2f)) { g.DrawRectangle(pen, win.X, win.Y, win.Width, win.Height); g.DrawLine(pen, win.X + win.Width / 2, win.Y, win.X + win.Width / 2, win.Bottom); }
            var cc = new PointF(LW - 130, 62);
            using (var pen = new Pen(p.Sub, 1.5f)) { g.DrawEllipse(pen, cc.X - 13, cc.Y - 13, 26, 26); double a = t * (working ? 2 : 0.2); g.DrawLine(pen, cc.X, cc.Y, cc.X + (float)Math.Sin(a) * 10, cc.Y - (float)Math.Cos(a) * 10); g.DrawLine(pen, cc.X, cc.Y, cc.X + (float)Math.Sin(a / 12) * 7, cc.Y - (float)Math.Cos(a / 12) * 7); }
            using (var b = new SolidBrush(Theme.Blend(p.Text, p.Card, 0.18f))) g.FillRectangle(b, 12, 152, LW - 24, 4);   // zemin çizgisi

            // ---- sunucu dolabı (veri hedefi)
            var rack = new RectangleF(LW - 62, 56, 38, 92);
            using (var b = new SolidBrush(Color.FromArgb(55, 62, 76))) g.FillRectangle(b, rack);
            for (int i = 0; i < 4; i++)
            {
                bool on = working && ((int)(t * (3 + i) * speed) % 2 == 0);
                Color led = err ? ((int)(t * 6) % 2 == 0 ? Color.Red : Color.DarkRed) : warn ? Color.Orange : on ? Color.LimeGreen : Color.FromArgb(60, 90, 60);
                if (off) led = Color.FromArgb(70, 70, 70);
                using (var b = new SolidBrush(Color.FromArgb(35, 40, 50))) g.FillRectangle(b, rack.X + 4, rack.Y + 6 + i * 22, rack.Width - 8, 16);
                using (var b = new SolidBrush(led)) g.FillEllipse(b, rack.X + rack.Width - 14, rack.Y + 11 + i * 22, 6, 6);
            }

            // ---- çalışanlar + masalar
            float[] xs = { 62, 122, 182 };
            string[] glyphs = Glyphs();
            Color[] shirts = { Color.FromArgb(70, 130, 200), Color.FromArgb(230, 140, 60), Color.FromArgb(110, 175, 100) };
            for (int i = 0; i < 3; i++)
            {
                float x = xs[i], baseY = 150;
                double ph = i * 1.7;
                float bob = working ? (float)Math.Sin(t * 8 * speed + ph) * 1.2f : (!err && !off ? (float)Math.Sin(t * 1.5 + ph) * 1.2f : 0);
                Color shirt = off ? Color.FromArgb(90, 90, 100) : shirts[i];
                // sandalye/gövde
                using (var b = new SolidBrush(shirt)) g.FillPath(b, Theme.Round(new RectangleF(x - 10, baseY - 52 + bob, 20, 26), 6));
                // baş
                using (var b = new SolidBrush(off ? Color.FromArgb(150, 150, 150) : Color.FromArgb(245, 205, 170))) g.FillEllipse(b, x - 9, baseY - 72 + bob, 18, 18);
                using (var b = new SolidBrush(Color.FromArgb(60, 45, 40))) g.FillPie(b, x - 9, baseY - 72 + bob, 18, 18, 180, 180);
                // yüz
                if (!off) using (var pen = new Pen(Color.FromArgb(60, 45, 40), 1.2f))
                {
                    g.DrawLine(pen, x - 4, baseY - 62 + bob, x - 4, baseY - 60 + bob); g.DrawLine(pen, x + 4, baseY - 62 + bob, x + 4, baseY - 60 + bob);
                    if (err) g.DrawArc(pen, x - 4, baseY - 58 + bob, 8, 5, 200, 140); else g.DrawArc(pen, x - 4, baseY - 60 + bob, 8, 5, 20, 140);
                }
                // kollar
                using (var pen = new Pen(shirt, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (err)   // el kaldırmış, alarm
                    { float w = (float)Math.Sin(t * 6 + ph) * 3; g.DrawLine(pen, x - 9, baseY - 46, x - 15 + w, baseY - 70); g.DrawLine(pen, x + 9, baseY - 46, x + 15 - w, baseY - 70); }
                    else if (off) { g.DrawLine(pen, x - 9, baseY - 46, x - 12, baseY - 30); g.DrawLine(pen, x + 9, baseY - 46, x + 12, baseY - 30); }
                    else
                    {
                        float a1 = working ? (float)Math.Sin(t * 14 * speed + ph) * 3 : 0, a2 = working ? (float)Math.Cos(t * 14 * speed + ph) * 3 : 0;
                        g.DrawLine(pen, x - 9, baseY - 46 + bob, x - 6, baseY - 28 + a1); g.DrawLine(pen, x + 9, baseY - 46 + bob, x + 6, baseY - 28 + a2);
                    }
                }
                // masa + monitör
                using (var b = new SolidBrush(Color.FromArgb(150, 110, 80))) g.FillRectangle(b, x - 24, baseY - 26, 48, 8);
                using (var b = new SolidBrush(Color.FromArgb(120, 85, 60))) { g.FillRectangle(b, x - 20, baseY - 18, 4, 18); g.FillRectangle(b, x + 16, baseY - 18, 4, 18); }
                var mon = new RectangleF(x - 11, baseY - 46, 22, 16);
                using (var b = new SolidBrush(Color.FromArgb(30, 34, 42))) g.FillRectangle(b, mon.X - 1.5f, mon.Y - 1.5f, mon.Width + 3, mon.Height + 3);
                if (err) { using (var pen = new Pen(Color.Red, 2f)) { g.DrawLine(pen, mon.X + 4, mon.Y + 3, mon.Right - 4, mon.Bottom - 3); g.DrawLine(pen, mon.Right - 4, mon.Y + 3, mon.X + 4, mon.Bottom - 3); } }
                else if (off) using (var b = new SolidBrush(Color.FromArgb(25, 28, 34))) g.FillRectangle(b, mon);
                else
                {
                    using (var b = new SolidBrush(Color.FromArgb(40, 90, 130))) g.FillRectangle(b, mon);
                    if (working) for (int k = 0; k < 4; k++)
                    { float ly = mon.Y + 2 + ((float)(t * 14 * speed + k * 4 + i * 3) % 12); using (var b = new SolidBrush(Color.FromArgb(160, 230, 255))) g.FillRectangle(b, mon.X + 3, ly, 8 + (k % 3) * 3, 1.6f); }
                }
                // uçan veri paketleri (görev işlevi): masadan sunucuya
                if (working)
                {
                    int count = st == St.Running ? 2 : 1;
                    for (int k = 0; k < count; k++)
                    {
                        double u = ((t * 0.45 * speed + i * 0.31 + k * 0.5) % 1.0);
                        float fx = x + 14 + (float)((rack.X - (x + 14)) * u), fy = baseY - 50 - (float)Math.Sin(u * Math.PI) * 38;
                        string gl = glyphs[(i + k + (int)(t * 0.45 * speed + i * 0.31 + k * 0.5)) % glyphs.Length];
                        using (var f = new Font("Segoe UI Symbol", 9.5f, FontStyle.Bold)) using (var b = new SolidBrush(Color.FromArgb((int)(255 * Math.Min(1, Math.Min(u * 6, (1 - u) * 6))), p.Accent)))
                            g.DrawString(gl, f, b, fx - 6, fy - 8);
                    }
                }
            }

            // ---- uyarı / uyku katmanları
            if (err)
            {
                bool on = (int)(t * 5) % 2 == 0;
                using (var b = new SolidBrush(on ? Color.Red : Color.DarkRed)) g.FillPie(b, LW / 2 - 14, 30, 28, 28, 180, 180);
                using (var b = new SolidBrush(Color.FromArgb(on ? 60 : 20, 255, 0, 0))) g.FillRectangle(b, wall);
                string msg = "⚠ " + (string.IsNullOrEmpty(Status?.Msg) ? "Görev hata verdi" : Status.Msg);
                if (msg.Length > 46) msg = msg.Substring(0, 46) + "…";
                using (var f = new Font("Segoe UI", 8.5f, FontStyle.Bold))
                {
                    var sz = g.MeasureString(msg, f);
                    var bub = new RectangleF(Math.Max(10, (LW - sz.Width) / 2 - 8), 62, Math.Min(LW - 20, sz.Width + 16), 24);
                    using (var gp = Theme.Round(bub, 8)) { g.FillPath(Brushes.White, gp); g.DrawPath(Pens.Red, gp); }
                    g.DrawString(msg, f, Brushes.DarkRed, bub.X + 8, bub.Y + 4);
                }
            }
            else if (warn)
            {
                using (var f = new Font("Segoe UI Emoji", 16f)) g.DrawString("⚠", f, Brushes.Orange, LW / 2 - 14, 34 + (float)Math.Sin(t * 4) * 2);
            }
            else if (off)
            {
                using (var b = new SolidBrush(Color.FromArgb(120, 10, 12, 18))) g.FillRectangle(b, wall);
                using (var f = new Font("Segoe UI", 12f, FontStyle.Bold)) { g.DrawString("z", f, Brushes.LightSteelBlue, 90, 70 - (float)((t * 12) % 20)); g.DrawString("Z", f, Brushes.LightSteelBlue, 160, 60 - (float)((t * 10) % 20)); }
            }

            // ---- alt bilgi: ilerleme + son/sonraki çalışma
            var bar = new RectangleF(14, 166, LW - 28, 8);
            using (var b = new SolidBrush(Theme.Blend(p.Text, p.Card, 0.10f))) g.FillPath(b, Theme.Round(bar, 4));
            Color pc = err ? Color.Red : warn ? Color.Orange : Color.FromArgb(40, 160, 95);
            if (st == St.Running) { float w = 70, x0 = bar.X + (float)(((t * 0.7) % 1.0) * (bar.Width - w)); using (var b = new SolidBrush(pc)) g.FillPath(b, Theme.Round(new RectangleF(x0, bar.Y, w, bar.Height), 4)); }
            else if (st == St.Healthy || err || warn) using (var b = new SolidBrush(pc)) g.FillPath(b, Theme.Round(bar, 4));
            string last = Status != null && Status.LastRun > 0 ? "Son: " + new DateTime(Status.LastRun).ToString("dd.MM HH:mm") : "Henüz çalışmadı";
            string every = Task.Every + " " + Task.Unit + (Task.Unit == "Gün" || Task.Unit == "Hafta" || Task.Unit == "Ay" ? " • " + Task.StartTime : "");
            using (var f = new Font("Segoe UI", 8.5f)) using (var b = new SolidBrush(p.Sub))
            {
                g.DrawString("🔧 " + Task.Job + "   ⏱ Her " + every, f, b, 14, 182);
                g.DrawString(last, f, b, 14, 200);
            }
        }
    }
}
