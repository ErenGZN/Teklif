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
    /// Teklif sayfasını PDF/Excel ile aynı çizim motoruyla ekranda gösterir. Düzenlenebilir hücrelere tıklayınca
    /// o hücrenin üzerinde bir giriş kutusu açılır (Excel'de hücreye yazmak gibi).
    /// </summary>
    public class SheetCanvas : Panel
    {
        class Surface : Control
        {
            public Bitmap Bmp;
            public Action<Graphics> Overlay;
            public Surface() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Theme.P.Back);
                if (Bmp != null) e.Graphics.DrawImageUnscaled(Bmp, 0, 0);
                if (Overlay != null) Overlay(e.Graphics);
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
            surf.MouseDown += ImgDown; surf.MouseUp += ImgUp;
            surf.Overlay = PaintOverlay;
            surf.MouseMove += (s, e) =>
            {
                if (imageEdit) { ImgMove(e); return; }
                if (!editable) { surf.Cursor = Cursors.Default; return; }
                var h = HitAt(e.Location);
                surf.Cursor = h == null ? Cursors.Default : (h.Kind == "custom" ? Cursors.Hand : Cursors.IBeam);
            };
            ImageService.Loaded += OnImg;
            Disposed += (s, e) => ImageService.Loaded -= OnImg;
        }

        // ------------------------------------------------------------------ görsel düzenleme modu (sürükle / boyutlandır)
        bool imageEdit;
        string selId;
        int dragMode;                 // 0: yok, 1: taşı, 2: boyutlandır
        Point dragStart;
        RectangleF dragRect0, ghost;

        /// <summary>Açıkken hücre düzenleme kapanır; logo/görsellere tıklayıp sürükleyerek taşınır, sağ alt köşeden boyutlandırılır.</summary>
        public bool ImageEdit
        {
            get { return imageEdit; }
            set { imageEdit = value; selId = null; dragMode = 0; CloseEditor(false); surf.Cursor = Cursors.Default; surf.Invalidate(); }
        }

        RectangleF HandleRect(RectangleF r) { float k = UiScale; return new RectangleF(r.Right - 12 / k, r.Bottom - 12 / k, 16 / k, 16 / k); }

        ImgHit ImgAt(Point p, out bool onHandle)
        {
            onHandle = false;
            float x = (p.X - Pad) / UiScale, y = (p.Y - Pad) / UiScale;
            for (int i = res.Imgs.Count - 1; i >= 0; i--)        // en üstte çizilen önce
            {
                var im = res.Imgs[i];
                if (HandleRect(im.R).Contains(x, y)) { onHandle = true; return im; }
                if (im.R.Contains(x, y)) return im;
            }
            return null;
        }

        void ImgDown(object sender, MouseEventArgs e)
        {
            if (!imageEdit || e.Button != MouseButtons.Left) return;
            bool hnd; var im = ImgAt(e.Location, out hnd);
            if (im == null) { selId = null; surf.Invalidate(); return; }
            selId = im.Id; dragMode = hnd ? 2 : 1; dragStart = e.Location; dragRect0 = im.R; ghost = im.R;
            surf.Capture = true; surf.Invalidate();
        }

        void ImgMove(MouseEventArgs e)
        {
            if (dragMode == 0)
            {
                bool hnd; var im = ImgAt(e.Location, out hnd);
                surf.Cursor = im == null ? Cursors.Default : (hnd ? Cursors.SizeNWSE : Cursors.SizeAll);
                return;
            }
            float dx = (e.X - dragStart.X) / UiScale, dy = (e.Y - dragStart.Y) / UiScale;
            if (dragMode == 1) ghost = new RectangleF(dragRect0.X + dx, dragRect0.Y + dy, dragRect0.Width, dragRect0.Height);
            else
            {
                float w = Math.Max(10, dragRect0.Width + dx);
                float h = (Control.ModifierKeys & Keys.Control) == Keys.Control ? Math.Max(10, dragRect0.Height + dy) : Math.Max(10, dragRect0.Height * w / dragRect0.Width);   // Ctrl: serbest oran
                ghost = new RectangleF(dragRect0.X, dragRect0.Y, w, h);
            }
            surf.Invalidate();
        }

        void ImgUp(object sender, MouseEventArgs e)
        {
            if (dragMode == 0) return;
            int mode = dragMode; dragMode = 0; surf.Capture = false;
            float dx = ghost.X - dragRect0.X, dy = ghost.Y - dragRect0.Y, dw = ghost.Width - dragRect0.Width, dh = ghost.Height - dragRect0.Height;
            if (Math.Abs(dx) < 0.5f && Math.Abs(dy) < 0.5f && Math.Abs(dw) < 0.5f && Math.Abs(dh) < 0.5f) { surf.Invalidate(); return; }
            var s = App.Settings;
            if (selId != null && selId.StartsWith("x:"))
            {
                var ex = s.ExtraImages.FirstOrDefault(x => "x:" + x.Id == selId);
                if (ex != null) { ex.X += dx; ex.Y += dy; ex.W = Math.Max(10, ex.W + dw); ex.H = Math.Max(10, ex.H + dh); }
            }
            else if (selId != null)
            {
                var a = s.Adj(selId);
                a.Dx += dx; a.Dy += dy; a.Dw += dw; a.Dh += dh;
            }
            App.SaveSettings();          // ağdaki tüm bilgisayarlarda aynı yerleşim
            Redraw();
        }

        /// <summary>Tüm varsayılan görsellerin konum/boyut farklarını sıfırlar.</summary>
        public void ResetImagePositions()
        {
            foreach (var a in App.Settings.ImgAdjs.Values) { a.Dx = a.Dy = a.Dw = a.Dh = 0; }
            App.SaveSettings(); Redraw();
        }

        void PaintOverlay(Graphics g)
        {
            if (!imageEdit) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = UiScale; var acc = Theme.P.Accent;
            foreach (var im in res.Imgs)
            {
                bool sel = im.Id == selId;
                var r = sel && dragMode != 0 ? ghost : im.R;
                var rc = new RectangleF(Pad + r.X * k, Pad + r.Y * k, r.Width * k, r.Height * k);
                using (var pen = new Pen(sel ? acc : Color.FromArgb(150, acc), sel ? 2f : 1.2f) { DashStyle = DashStyle.Dash }) g.DrawRectangle(pen, rc.X, rc.Y, rc.Width, rc.Height);
                using (var b = new SolidBrush(acc)) g.FillRectangle(b, rc.Right - 8, rc.Bottom - 8, 11, 11);
                if (sel)
                    using (var f = new Font("Segoe UI", 8f, FontStyle.Bold)) using (var b = new SolidBrush(acc))
                    { g.FillRectangle(b, rc.X, rc.Y - 17, g.MeasureString(im.Name, f).Width + 8, 17); g.DrawString(im.Name, f, Brushes.White, rc.X + 4, rc.Y - 16); }
            }
            using (var f = new Font("Segoe UI", 9f, FontStyle.Bold))
            {
                string hint = "Görsel düzenleme: görseli sürükleyerek taşıyın, sağ alt köşeden boyutlandırın (Ctrl: serbest oran). Bitince \"Düzenlemeyi Bitir\"e basın.";
                var sz = g.MeasureString(hint, f);
                using (var b = new SolidBrush(Color.FromArgb(220, acc))) g.FillRectangle(b, 6, 6, sz.Width + 14, sz.Height + 6);
                g.DrawString(hint, f, Brushes.White, 13, 9);
            }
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
            if (!editable || imageEdit) return;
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
