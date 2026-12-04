using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    public class Palette
    {
        public Color Back, Panel, Card, Text, Sub, Accent, AccentText, Border, Header, HeaderText, Alt, Input, Select;
    }

    /// <summary>5 hazır tema + 1 özel tema (renk kodlarıyla) + koyu mod.</summary>
    public static class Theme
    {
        public static readonly string[] Names = { "Okyanus", "Orman", "Gün Batımı", "Lavanta", "Gül", "Özel" };

        static Color C(int r, int g, int b) => Color.FromArgb(r, g, b);
        static Color Hex(string h, Color def) { try { return ColorTranslator.FromHtml(h); } catch { return def; } }

        static Palette Light(Color back, Color card, Color text, Color accent, Color header)
        {
            return new Palette
            {
                Back = back, Panel = card, Card = card, Text = text, Sub = Blend(text, card, 0.45f),
                Accent = accent, AccentText = Color.White, Border = Blend(text, card, 0.14f),
                Header = header, HeaderText = Color.White, Alt = Blend(back, card, 0.5f), Input = card,
                Select = Blend(accent, card, 0.20f)
            };
        }

        public static Color Blend(Color a, Color b, float t)   // t=a oranı
        {
            return Color.FromArgb((int)(a.R * t + b.R * (1 - t)), (int)(a.G * t + b.G * (1 - t)), (int)(a.B * t + b.B * (1 - t)));
        }

        static Color AccentOf(string name)
        {
            switch (name)
            {
                case "Orman": return C(46, 125, 84);
                case "Gün Batımı": return C(214, 106, 43);
                case "Lavanta": return C(112, 87, 168);
                case "Gül": return C(200, 70, 110);
                case "Özel": return Hex(App.Settings.CustomAccent, C(31, 111, 139));
                default: return C(31, 111, 139);
            }
        }

        static Palette Build(string name)
        {
            switch (name)
            {
                case "Orman": return Light(C(241, 246, 242), Color.White, C(28, 40, 33), AccentOf(name), C(36, 66, 52));
                case "Gün Batımı": return Light(C(251, 245, 240), Color.White, C(46, 34, 28), AccentOf(name), C(86, 52, 38));
                case "Lavanta": return Light(C(245, 242, 250), Color.White, C(36, 30, 52), AccentOf(name), C(62, 52, 92));
                case "Gül": return Light(C(251, 242, 245), Color.White, C(52, 28, 38), AccentOf(name), C(94, 40, 60));
                case "Özel":
                    var s = App.Settings;
                    return Light(Hex(s.CustomBack, C(240, 243, 247)), Hex(s.CustomCard, Color.White), Hex(s.CustomText, C(32, 38, 46)), Hex(s.CustomAccent, C(31, 111, 139)), Hex(s.CustomHeader, C(52, 73, 94)));
                default: return Light(C(240, 243, 247), Color.White, C(32, 38, 46), AccentOf("Okyanus"), C(52, 73, 94));
            }
        }

        static Palette DarkOf(string name)
        {
            var acc = Blend(AccentOf(name), Color.White, 0.75f);
            return new Palette
            {
                Back = C(22, 24, 29), Panel = C(31, 34, 40), Card = C(38, 42, 49), Text = C(232, 234, 237), Sub = C(150, 158, 170),
                Accent = acc, AccentText = Color.White, Border = C(58, 63, 72), Header = C(45, 52, 64), HeaderText = Color.White,
                Alt = C(34, 38, 45), Input = C(45, 49, 57), Select = Blend(acc, C(38, 42, 49), 0.32f)
            };
        }

        static string cacheKey; static Palette cache;
        public static bool Dark => App.Settings.DarkMode;
        public static Palette P
        {
            get
            {
                var s = App.Settings;
                string k = s.Theme + "|" + s.DarkMode + "|" + s.CustomBack + s.CustomCard + s.CustomText + s.CustomAccent + s.CustomHeader;
                if (k != cacheKey) { cache = s.DarkMode ? DarkOf(s.Theme) : Build(s.Theme); cacheKey = k; }
                return cache;
            }
        }

        public static Font UI = new Font("Segoe UI", 9.5f);
        public static Font UIBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        public static Font Title = new Font("Segoe UI Semibold", 15f);

        public static void Apply(Control c)
        {
            ApplyOne(c);
            foreach (Control ch in c.Controls) Apply(ch);
            c.Invalidate();
        }

        static void ApplyOne(Control c)
        {
            var p = P;
            string tag = c.Tag as string;
            if (tag == "keep" || c is TabButton) return;

            if (c is DataGridView) { StyleGrid((DataGridView)c); return; }
            if (c is RoundButton) { c.BackColor = p.Card; c.ForeColor = p.Text; c.Invalidate(); return; }
            if (c is TextBox || c is ComboBox || c is NumericUpDown || c is DateTimePicker || c is ListBox)
            {
                c.BackColor = p.Input; c.ForeColor = p.Text;
                if (c is ComboBox) ((ComboBox)c).FlatStyle = FlatStyle.Flat;
                return;
            }
            if (c is Label) { c.BackColor = Color.Transparent; c.ForeColor = tag == "sub" ? p.Sub : p.Text; return; }
            if (c is CheckBox || c is RadioButton) { c.ForeColor = p.Text; c.BackColor = Color.Transparent; return; }
            if (c is PictureBox) return;
            if (c is SheetCanvas) { c.BackColor = p.Back; return; }
            if (c is Form || c is UserControl || c is Panel || c is FlowLayoutPanel || c is TableLayoutPanel || c is SplitContainer || c.GetType().Name == "SplitterPanel")
            {
                c.BackColor = tag == "card" ? p.Card : tag == "panel" ? p.Panel : p.Back;
                c.ForeColor = p.Text;
            }
        }

        public static void StyleGrid(DataGridView g)
        {
            var p = P;
            g.EnableHeadersVisualStyles = false;
            g.BackgroundColor = p.Card;
            g.GridColor = p.Border;
            g.BorderStyle = BorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.DefaultCellStyle.BackColor = p.Card;
            g.DefaultCellStyle.ForeColor = p.Text;
            g.DefaultCellStyle.SelectionBackColor = p.Select;
            g.DefaultCellStyle.SelectionForeColor = p.Text;
            g.AlternatingRowsDefaultCellStyle.BackColor = p.Alt;
            g.ColumnHeadersDefaultCellStyle.BackColor = p.Header;
            g.ColumnHeadersDefaultCellStyle.ForeColor = p.HeaderText;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = p.Header;
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8f, FontStyle.Bold);   // başlıklar taşmasın
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            g.RowHeadersVisible = false;
            g.Font = UI;
            foreach (DataGridViewColumn col in g.Columns)
                if (col.Tag is Color) col.HeaderCell.Style.BackColor = (Color)col.Tag;
        }

        public static void DoubleBuffer(Control c)
        {
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(c, true, null);
        }

        public static RoundButton MakeButton(string text, EventHandler click, bool ghost = false, int width = 0)
        {
            var b = new RoundButton { Text = text, Height = 34, Font = new Font("Segoe UI", 9.5f), Ghost = ghost, Margin = new Padding(0, 0, 6, 4) };
            if (width > 0) { b.AutoSize = false; b.Width = width; }
            if (click != null) b.Click += click;
            return b;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var gp = new GraphicsPath(); float d = rad * 2;
            gp.AddArc(r.X, r.Y, d, d, 180, 90); gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure(); return gp;
        }
    }

    /// <summary>Yuvarlak köşeli, hover/basılı efektli, ikon+yazı destekli modern buton.</summary>
    public class RoundButton : Button
    {
        public bool Ghost;                       // true: çerçeveli/şeffaf stil, false: dolu vurgu rengi
        bool hover, down;
        public RoundButton()
        {
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }
        public override Size GetPreferredSize(Size proposedSize)
        {
            var sz = TextRenderer.MeasureText(Text, Font);
            return new Size(sz.Width + 28, Math.Max(34, Height));
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.P; var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : p.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            Color fill, fore, border;
            if (!Enabled) { fill = Theme.Blend(p.Text, p.Card, 0.08f); fore = p.Sub; border = p.Border; }
            else if (Ghost)
            {
                fill = down ? Theme.Blend(p.Accent, p.Card, 0.25f) : hover ? Theme.Blend(p.Accent, p.Card, 0.12f) : p.Card;
                fore = hover ? p.Accent : p.Text; border = hover ? p.Accent : p.Border;
            }
            else
            {
                fill = down ? Theme.Blend(p.Accent, Color.Black, 0.8f) : hover ? Theme.Blend(p.Accent, Color.White, 0.88f) : p.Accent;
                fore = p.AccentText; border = fill;
            }
            using (var gp = Theme.Round(r, 9))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, gp);
                using (var pen = new Pen(border, 1f)) g.DrawPath(pen, gp);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Üst menüdeki hap (pill) şeklinde sekme butonu.</summary>
    public class TabButton : Button
    {
        public bool Selected;
        bool hover;
        public TabButton()
        {
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand; Height = 36; Font = new Font("Segoe UI Semibold", 9.5f);
        }
        static readonly Font fNormal = new Font("Segoe UI Semibold", 9.5f), fSmall = new Font("Segoe UI Semibold", 8.5f);
        public bool Compact { get; private set; }
        public void SetCompact(bool c) { Compact = c; Font = c ? fSmall : fNormal; FitWidth(); }
        public void FitWidth() { Width = TextRenderer.MeasureText(Text, Font).Width + (Compact ? 18 : 30); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var p = Theme.P; var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : p.Panel);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(1, 2, Width - 3, Height - 5);
            using (var gp = Theme.Round(r, 14))
            {
                if (Selected) using (var b = new SolidBrush(p.Accent)) g.FillPath(b, gp);
                else if (hover) using (var b = new SolidBrush(Theme.Blend(p.Accent, p.Panel, 0.14f))) g.FillPath(b, gp);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), Selected ? p.AccentText : (hover ? p.Accent : p.Text),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }
}
