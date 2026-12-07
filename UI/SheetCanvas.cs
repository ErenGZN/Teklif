using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>
    /// Teklif sayfasını PDF/Excel ile aynı çizim motoruyla ekranda gösterir. Düzenlenebilir hücrelere tıklayınca
    /// o hücrenin üzerinde bir giriş kutusu açılır (Excel'de hücreye yazmak gibi).
    /// </summary>
    public class SheetCanvas : Panel
    {
        class Surface : Control
        {
            public Bitmap Bmp;
            public Surface() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Theme.P.Back);
                if (Bmp != null) e.Graphics.DrawImageUnscaled(Bmp, 0, 0);
            }
        }

        float UiScale => Math.Max(1f, DeviceDpi / 96f);      // yüksek DPI'da sayfa orantılı büyür ve keskin çizilir
        int Pad => (int)Math.Round(16 * UiScale);
        readonly Surface surf = new Surface();
        SheetModel model;
        RenderResult res = new RenderResult();
        bool editable, showInternal;
        Control editor;

        /// <summary>(hit id, yeni metin)</summary>
        public event Action<string, string> Edited;
        public event Action FooterClicked;
        /// <summary>Özel ürün satırına tıklandı (satır indeksi).</summary>
        public event Action<int> CustomClicked;

        public SheetCanvas()
        {
            AutoScroll = true;
            Dock = DockStyle.Fill;
            surf.Location = new Point(0, 0);
            Controls.Add(surf);
            surf.MouseClick += Surf_MouseClick;
            surf.MouseMove += (s, e) =>
            {
                if (!editable) { surf.Cursor = Cursors.Default; return; }
                var h = HitAt(e.Location);
                surf.Cursor = h == null ? Cursors.Default : (h.Kind == "custom" ? Cursors.Hand : Cursors.IBeam);
            };
            ImageService.Loaded += OnImg;
            Disposed += (s, e) => ImageService.Loaded -= OnImg;
        }

        void OnImg(string k)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { SheetRenderer.ClearImageCache(); Redraw(); })); } catch { }
        }

        public void SetModel(SheetModel m, bool editable, bool showInternal)
        {
            model = m; this.editable = editable; this.showInternal = showInternal;
            Redraw();
        }

        public void Redraw()
        {
            if (model == null) return;
            CloseEditor(false);
            var pos = new Point(-AutoScrollPosition.X, -AutoScrollPosition.Y);
            var old = surf.Bmp;
            surf.Bmp = SheetRenderer.RenderBitmap(model, showInternal, UiScale, out res);
            old?.Dispose();
            surf.Size = new Size(surf.Bmp.Width + 2 * Pad, surf.Bmp.Height + 2 * Pad);
            // sayfa kenar boşluğu için bitmap'i kaydır
            var padded = new Bitmap(surf.Size.Width, surf.Size.Height);
            using (var g = Graphics.FromImage(padded)) { g.Clear(Theme.P.Back); g.DrawImageUnscaled(surf.Bmp, Pad, Pad); }
            surf.Bmp.Dispose(); surf.Bmp = padded;
            AutoScrollMinSize = surf.Size;
            AutoScrollPosition = pos;
            surf.Invalidate();
        }

        Hit HitAt(Point p)
        {
            float x = (p.X - Pad) / UiScale, y = (p.Y - Pad) / UiScale;
            // ürün satırı hücreleri tablodakiyle çakışmaz; en küçük alanı seç
            return res.Hits.Where(h => h.R.Contains(x, y)).OrderBy(h => h.R.Width * h.R.Height).FirstOrDefault();
        }

        void Surf_MouseClick(object sender, MouseEventArgs e)
        {
            if (!editable) return;
            var h = HitAt(e.Location);
            if (h == null) { CloseEditor(true); return; }
            if (h.Kind == "footer") { FooterClicked?.Invoke(); return; }
            if (h.Kind == "custom") { int ci; if (int.TryParse(h.Id.Substring(2), out ci)) CustomClicked?.Invoke(ci); return; }
            OpenEditor(h);
        }

        void OpenEditor(Hit h)
        {
            CloseEditor(true);
            float k = UiScale; var r = new Rectangle((int)(h.R.X * k) + Pad + 1, (int)(h.R.Y * k) + Pad + 1, (int)(h.R.Width * k) - 2, (int)(h.R.Height * k) - 2);
            if (h.Kind == "combo")
            {
                var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(r.X, r.Y + r.Height / 2 - 12, r.Width, 24), Font = new Font("Segoe UI", 9f) };
                foreach (var p in App.Settings.People) cb.Items.Add(p.Name);
                cb.SelectedItem = h.Text;
                cb.SelectedIndexChanged += (s, e) => { string v = cb.SelectedItem as string ?? ""; CloseEditor(false); Edited?.Invoke(h.Id, v); };
                cb.LostFocus += (s, e) => CloseEditor(false);
                surf.Controls.Add(cb); editor = cb; cb.Focus(); cb.DroppedDown = true;
                return;
            }
            var tb = new TextBox { Text = h.Text, Bounds = r, Font = new Font("Segoe UI", 9.5f), BorderStyle = BorderStyle.FixedSingle };
            if (h.Kind == "multi") { tb.Multiline = true; tb.ScrollBars = ScrollBars.Vertical; tb.AcceptsReturn = true; }
            else
            {
                tb.Height = 26; tb.Top = r.Y + Math.Max(0, (r.Height - 26) / 2);
                tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Commit(h); } else if (e.KeyCode == Keys.Escape) CloseEditor(false); };
            }
            tb.Tag = h;
            tb.LostFocus += (s, e) => Commit(h);
            surf.Controls.Add(tb); editor = tb; tb.Focus(); tb.SelectAll();
        }

        void Commit(Hit h)
        {
            var tb = editor as TextBox;
            if (tb == null) return;
            string v = tb.Text;
            CloseEditor(false);
            if (v != h.Text) Edited?.Invoke(h.Id, v);
        }

        void CloseEditor(bool commit)
        {
            if (editor == null) return;
            var e = editor; editor = null;
            try { surf.Controls.Remove(e); e.Dispose(); } catch { }
        }
    }
}
