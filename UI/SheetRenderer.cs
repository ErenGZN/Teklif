using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    public class Hit
    {
        public RectangleF R;
        public string Id;          // f:proj, f:no, f:cust, f:auth, f:tel, f:mail, f:sales, q:0, m:0, g:0, d:0, note, footer
        public string Kind = "text";   // text | multi | combo | footer
        public string Text = "";
    }

    /// <summary>Teklifteki bir görselin ekrandaki konumu (düzenleme modunda sürükleme/boyutlandırma için).</summary>
    public class ImgHit
    {
        public string Id;        // logoL, logoR, wm1, wm2, wm3, wide, foot:<yol> veya x:<ek görsel id>
        public string Name;
        public RectangleF R;
        public bool Extra;
    }

    public class RenderResult
    {
        public List<ImgHit> Imgs = new List<ImgHit>();
        public float FooterTop;
        public float Width, Height, PrintWidth;
        public List<float> Breaks = new List<float>();
        public List<Hit> Hits = new List<Hit>();
    }

    /// <summary>
    /// Excel "Teklif" sayfasının (B-K yazdırma alanı) birebir çizimi: sütun genişlikleri, satır yükseklikleri,
    /// Calibri yazı boyutları, ince kenarlıklar, gri başlık/ayraç bantları, silik ikonlar, silik geniş logo ve alt görsel şeridi.
    /// Ekranda, PDF'te ve Excel dışa aktarmada aynı görünüm için tek çizim kodu kullanılır.
    /// </summary>
    public static partial class SheetRenderer
    {
        // Excel sütun genişlikleri (piksel): B C D E F G H I J K
        public static readonly float[] ColW = { 24, 148, 82, 198, 53, 100, 100, 100, 100, 108 };
        public static readonly float[] IntW = { 80, 100, 100, 100, 110, 70 };   // iskonto, kod, malzeme, işçilik, nihai, kar
        public const float Gap = 24;
        static readonly Color TextC = Color.FromArgb(0x40, 0x40, 0x40);
        static readonly Color HeadFill = Color.FromArgb(0xD9, 0xD9, 0xD9);
        static readonly Color BandFill = Color.FromArgb(0xA6, 0xA6, 0xA6);

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static Font F(float pt, bool bold = true)
        {
            string k = pt + (bold ? "b" : "r");
            Font f;
            if (!fonts.TryGetValue(k, out f))
            {
                string name = "Calibri";
                try { using (var t = new Font(name, 9f)) { if (t.Name != name) name = "Segoe UI"; } } catch { name = "Segoe UI"; }
                f = new Font(name, pt * 96f / 72f, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                fonts[k] = f;
            }
            return f;
        }

        // ---------------- görsel önbelleği ----------------
        static readonly Dictionary<string, Image> imgCache = new Dictionary<string, Image>();
        public static void ClearImageCache()
        {
            foreach (var i in imgCache.Values) { try { i?.Dispose(); } catch { } }
            imgCache.Clear();
        }

        static Image Load(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            string p = Paths.Res(path);
            Image im;
            if (imgCache.TryGetValue(p, out im)) return im;
            try
            {
                if (File.Exists(p)) using (var ms = new MemoryStream(File.ReadAllBytes(p))) im = new Bitmap(Image.FromStream(ms));
            }
            catch { im = null; }
            imgCache[p] = im;
            return im;
        }

        /// <summary>Ürün görseli; özel ürünlerde kullanıcının seçtiği dosya.</summary>
        static Image LineImage(SheetLine l)
        {
            return string.IsNullOrEmpty(l.CustomId) ? ProductImage(l.Kod) : Load(l.ImagePath);
        }

        static Image ProductImage(string kod)
        {
            string key = "prod:" + kod;
            Image im;
            if (imgCache.TryGetValue(key, out im)) return im;
            im = ImageService.Full(kod, 220);
            if (im == null) { ImageService.Get(kod, 100); return null; }   // indirmeyi başlat, gelince yeniden çizilir
            imgCache[key] = im;
            return im;
        }

        static void DrawFit(Graphics g, Image img, RectangleF box, ImageAttributes attr = null)
        {
            if (img == null || box.Width <= 0 || box.Height <= 0) return;
            double sc = Math.Min(box.Width / img.Width, box.Height / img.Height);
            float w = (float)(img.Width * sc), h = (float)(img.Height * sc);
            var dest = new RectangleF(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
            if (attr == null) g.DrawImage(img, dest);
            else g.DrawImage(img, Rectangle.Round(dest), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, attr);
        }

        /// <summary>
        /// Ayarlanabilir görsel: varsayılan kutu (def) üzerine kullanıcının kayma/boyut farkı uygulanır; gizliyse çizilmez.
        /// Konumu RenderResult.Imgs'e eklenir (düzenleme modu için). defAlpha &lt; 0 ise opak çizilir.
        /// </summary>
        internal static void DrawImg(Graphics g, RenderResult res, string id, string name, string path, RectangleF def, float defAlpha)
        {
            var adj = App.Settings.Adj(id);
            if (!adj.Visible) return;
            var r = new RectangleF(def.X + adj.Dx, def.Y + adj.Dy, Math.Max(10, def.Width + adj.Dw), Math.Max(10, def.Height + adj.Dh));
            float a = adj.Alpha >= 0 ? adj.Alpha / 100f : defAlpha;
            var im = Load(path);
            if (im != null)
            {
                if (a < 0 || a >= 0.999f) DrawFit(g, im, r);
                else using (var at = Alpha(a)) DrawFit(g, im, r, at);
            }
            res.Imgs.Add(new ImgHit { Id = id, Name = name, R = r });
        }

        /// <summary>Ek görseller (Ayarlar > Görseller'den eklenen) en üstte çizilir.</summary>
        internal static void DrawExtras(Graphics g, RenderResult res)
        {
            foreach (var e in App.Settings.ExtraImages)
            {
                if (!e.Visible) continue;
                float oy = e.Anchor == "footer" ? res.FooterTop : 0;
                var rc = new RectangleF(e.X, oy + e.Y, Math.Max(10, e.W), Math.Max(10, e.H));
                var im = Load(e.Path);
                float a = Math.Max(0, Math.Min(100, e.Alpha)) / 100f;
                if (im != null) { if (a >= 0.999f) DrawFit(g, im, rc); else using (var at = Alpha(a)) DrawFit(g, im, rc, at); }
                res.Imgs.Add(new ImgHit { Id = "x:" + e.Id, Name = e.Name, R = rc, Extra = true });
            }
        }

        /// <summary>Alt şerit görselleri: görünür olanlar yan yana ortalanır. Hiç görsel çizilmediyse false.</summary>
        internal static bool DrawFooterImages(Graphics g, RenderResult res, float x0, float y, float fh, float printW)
        {
            var paths = App.Settings.FooterImages.Where(p => App.Settings.Adj("foot:" + p).Visible && Load(p) != null).ToList();
            if (paths.Count == 0) return false;
            float target = fh - 14, gap = 18;
            var ims = paths.Select(Load).ToList();
            var ws = ims.Select(i => target * i.Width / i.Height).ToList();
            float total = ws.Sum() + gap * (paths.Count - 1), k = Math.Min(1f, (printW - 30) / total), x = x0 + (printW - total * k) / 2;
            for (int i = 0; i < paths.Count; i++)
            {
                float w = ws[i] * k;
                DrawImg(g, res, "foot:" + paths[i], "Alt görsel: " + Path.GetFileName(paths[i]), paths[i], new RectangleF(x, y + (fh - target * k) / 2, w, target * k), -1f);
                x += w + gap * k;
            }
            return true;
        }

        internal static ImageAttributes Alpha(float a)
        {
            var ia = new ImageAttributes();
            ia.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Max(0f, Math.Min(1f, a)) }, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
            return ia;
        }

        static void Txt(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h, StringAlignment v = StringAlignment.Center, bool wrap = true, float pad = 3)
        {
            if (string.IsNullOrEmpty(s)) return;
            using (var sf = new StringFormat { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisCharacter })
            {
                if (!wrap) sf.FormatFlags |= StringFormatFlags.NoWrap;
                using (var b = new SolidBrush(c))
                    g.DrawString(s, f, b, new RectangleF(r.X + pad, r.Y, Math.Max(1, r.Width - 2 * pad), r.Height), sf);
            }
        }

        static bool noBorders;      // "Çizgileri kaldır" seçeneği

        static void Box(Graphics g, RectangleF r, Color? fill = null)
        {
            if (fill.HasValue) using (var b = new SolidBrush(fill.Value)) g.FillRectangle(b, r);
            if (!noBorders) g.DrawRectangle(Pens.Black, r.X, r.Y, r.Width, r.Height);
        }

        static string Qty(double q) => q.ToString("0.##", U.TR);

        // =====================================================================
        /// <summary>Tüm teklifi (0,0) noktasından başlayarak çizer. internalCols=true ise sağa dahili maliyet sütunlarını da ekler (sadece ekranda).</summary>
        public static RenderResult Draw(Graphics g, SheetModel m, bool internalCols)
        {
            if (m.Form == "Online") return DrawOnline(g, m, internalCols);
            if (m.Form == "SSH") return DrawSsh(g, m, internalCols);
            var s = App.Settings;
            noBorders = m.NoBorders;
            var res = new RenderResult();
            float[] cx = new float[ColW.Length + 1];
            for (int i = 0; i < ColW.Length; i++) cx[i + 1] = cx[i] + ColW[i];
            float printW = cx[ColW.Length];
            res.PrintWidth = printW;
            float ix0 = printW + Gap;
            float[] ic = new float[IntW.Length + 1]; ic[0] = ix0;
            for (int i = 0; i < IntW.Length; i++) ic[i + 1] = ic[i] + IntW[i];
            res.Width = internalCols ? ic[IntW.Length] : printW;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            float y = 0;
            // ---------------- SATIR 1: sol logo | adres metni | sağ logo (h=70) ----------------
            Box(g, new RectangleF(cx[0], y, cx[2] - cx[0], 70));
            Box(g, new RectangleF(cx[2], y, cx[8] - cx[2], 70));
            Box(g, new RectangleF(cx[8], y, cx[10] - cx[8], 70));
            DrawImg(g, res, "logoL", "Sol logo", s.LeftLogo, new RectangleF(cx[0] + 8, y + 6, cx[2] - cx[0] - 16, 58), -1f);
            DrawImg(g, res, "logoR", "Sağ logo", s.RightLogo, new RectangleF(cx[8] + 8, y + 6, cx[10] - cx[8] - 16, 58), -1f);
            Txt(g, m.CompanyText, F(8), TextC, new RectangleF(cx[2], y, cx[8] - cx[2], 70), StringAlignment.Near, StringAlignment.Center, true, 8);
            y += 70;

            // ---------------- SATIR 2: BAŞLIK (ortada, 20pt) + tarih (h=55) ----------------
            Box(g, new RectangleF(cx[0], y, cx[8] - cx[0], 55));
            Txt(g, m.L("title"), F(20), TextC, new RectangleF(cx[0], y, cx[8] - cx[0], 55), StringAlignment.Center);
            Box(g, new RectangleF(cx[8], y, cx[9] - cx[8], 55));
            Box(g, new RectangleF(cx[9], y, cx[10] - cx[9], 55));
            Txt(g, m.L("date"), F(8), TextC, new RectangleF(cx[8], y, cx[9] - cx[8], 55), StringAlignment.Near);
            Txt(g, m.Date.ToString("dd.MM.yyyy"), F(8), Color.Black, new RectangleF(cx[9], y, cx[10] - cx[9], 55), StringAlignment.Center);
            y += 55;

            // ---------------- SATIR 3-8: proje bilgileri (h=33) ----------------
            float blockTop = y; const float rh = 33;
            string[] lk = { "projectName", "projectNo", "customer", "authorized", "tel", "email" };
            string[] lv = { m.ProjeAdi, m.ProjeNo, m.Musteri, m.Yetkili, m.MusteriTel, m.MusteriEposta };
            string[] hid = { "f:proj", "f:no", "f:cust", "f:auth", "f:tel", "f:mail" };
            // silik ikonlar (kutulardan önce çizilir, böylece yazılar üstte kalır)
            float icTop = blockTop, icH = rh * 6 + 1 + 8.5f - 0;
            using (var at = Alpha(s.WatermarkAlpha / 100f))
            {
                DrawImg(g, res, "wm1", "Silik ikon 1", s.Watermark1, new RectangleF(cx[1] + 61, icTop, 216, icH), s.WatermarkAlpha / 100f);
                DrawImg(g, res, "wm2", "Silik ikon 2", s.Watermark2, new RectangleF(cx[3] + 100, icTop, cx[5] + 69 - (cx[3] + 100), icH), s.WatermarkAlpha / 100f);
                DrawImg(g, res, "wm3", "Silik ikon 3", s.Watermark3, new RectangleF(cx[6] + 51, icTop, cx[8] + 65 - (cx[6] + 51), icH), s.WatermarkAlpha / 100f);
            }
            for (int i = 0; i < 6; i++)
            {
                float ry = blockTop + i * rh;
                Box(g, new RectangleF(cx[0], ry, cx[2] - cx[0], rh));
                Txt(g, m.L(lk[i]), F(8), TextC, new RectangleF(cx[0], ry, cx[2] - cx[0], rh), StringAlignment.Near);
                Box(g, new RectangleF(cx[2], ry, cx[5] - cx[2], rh));
                Txt(g, lv[i], F(8), TextC, new RectangleF(cx[2], ry, cx[5] - cx[2], rh), StringAlignment.Center);
                res.Hits.Add(new Hit { R = new RectangleF(cx[2], ry, cx[5] - cx[2], rh), Id = hid[i], Text = lv[i] ?? "" });
            }
            string[] rl = { m.L("salesManager"), m.L("tel"), m.L("email") };
            string[] rv = { m.SatisYoneticisi, m.SatisTel, m.SatisEposta };
            for (int i = 0; i < 3; i++)
            {
                float ry = blockTop + i * rh * 2;
                Box(g, new RectangleF(cx[5], ry, cx[8] - cx[5], rh * 2));
                Txt(g, rl[i], F(8), TextC, new RectangleF(cx[5], ry, cx[8] - cx[5], rh * 2), StringAlignment.Near);
                Box(g, new RectangleF(cx[8], ry, cx[10] - cx[8], rh * 2));
                Txt(g, rv[i], F(8), TextC, new RectangleF(cx[8], ry, cx[10] - cx[8], rh * 2), StringAlignment.Near);
            }
            res.Hits.Add(new Hit { R = new RectangleF(cx[8], blockTop, cx[10] - cx[8], rh * 2), Id = "f:sales", Kind = "combo", Text = m.SatisYoneticisi ?? "" });
            y = blockTop + rh * 6;
            res.Breaks.Add(y);
            y += 1;   // satır 9 (0.75pt ayraç)

            // ---------------- SATIR 10: tablo başlığı (h=45) ----------------
            string[] hk = { "colNo", "colImage", "colCode", "colDesc", "colQty", "colMaterial", "colGroup", "colList", "colDisc", "colTotal" };
            for (int i = 0; i < 10; i++)
            {
                var r = new RectangleF(cx[i], y, cx[i + 1] - cx[i], 45);
                Box(g, r, HeadFill);
                Txt(g, m.L(hk[i]), F(6.5f), Color.Black, r, StringAlignment.Center, StringAlignment.Center, true, 1);
            }
            if (internalCols)
            {
                string[] ih = { "İSKONTO ORANI", "ÜRÜN KODU", "MALZEME", "İŞÇİLİK", "NİHAİ MALİYET", "KAR" };
                for (int i = 0; i < 6; i++)
                {
                    var r = new RectangleF(ic[i], y, ic[i + 1] - ic[i], 45);
                    Box(g, r, Color.FromArgb(0x5A, 0x5A, 0x64));
                    Txt(g, ih[i], F(7.5f), Color.White, r, StringAlignment.Center, StringAlignment.Center, true, 1);
                }
            }
            y += 45;
            // ---------------- SATIR 11: gri ayraç (h=4) ----------------
            Box(g, new RectangleF(cx[0], y, printW - cx[0], 4), BandFill);
            y += 4;
            res.Breaks.Add(y);

            // ---------------- ÜRÜN SATIRLARI ----------------
            Font fp = F(7);
            var dup = new HashSet<string>(m.Lines.GroupBy(x => x.Kod).Where(x => x.Count() > 1).Select(x => x.Key));
            for (int n = 0; n < m.Lines.Count; n++)
            {
                var l = m.Lines[n];
                string desc = l.Tanim + (string.IsNullOrEmpty(l.Aciklama) ? "" : " ------- " + l.Aciklama);
                float textH = g.MeasureString(desc, fp, (int)(cx[4] - cx[3] - 6)).Height;
                float h = Math.Max(80f, textH + 12);

                for (int i = 0; i < 10; i++) Box(g, new RectangleF(cx[i], y, cx[i + 1] - cx[i], h));
                Txt(g, (n + 1).ToString(), fp, Color.Black, new RectangleF(cx[0], y, cx[1] - cx[0], h), StringAlignment.Center, StringAlignment.Center, false, 0);
                var pim = LineImage(l);
                if (pim != null) DrawFit(g, pim, new RectangleF(cx[1] + 10, y + 4, cx[2] - cx[1] - 20, h - 8));
                Txt(g, l.Disp, fp, Color.Black, new RectangleF(cx[2], y, cx[3] - cx[2], h), StringAlignment.Near);
                Txt(g, desc, fp, Color.Black, new RectangleF(cx[3], y, cx[4] - cx[3], h), StringAlignment.Near);
                Txt(g, Qty(l.Qty), fp, Color.Black, new RectangleF(cx[4], y, cx[5] - cx[4], h), StringAlignment.Center, StringAlignment.Center, false, 0);
                Txt(g, string.IsNullOrEmpty(l.Material) && dup.Contains(l.Kod) ? l.GrupAdi : l.Material, fp, Color.Black, new RectangleF(cx[5], y, cx[6] - cx[5], h), StringAlignment.Center);
                Txt(g, l.ProductGroup, fp, Color.Black, new RectangleF(cx[6], y, cx[7] - cx[6], h), StringAlignment.Center);
                Txt(g, m.Money(l.List), fp, Color.Black, new RectangleF(cx[7], y, cx[8] - cx[7], h), StringAlignment.Center, StringAlignment.Center, false, 0);
                Txt(g, m.Money(l.Unit), fp, Color.Black, new RectangleF(cx[8], y, cx[9] - cx[8], h), StringAlignment.Center, StringAlignment.Center, false, 0);
                Txt(g, m.Money(l.Total), fp, Color.Black, new RectangleF(cx[9], y, cx[10] - cx[9], h), StringAlignment.Center, StringAlignment.Center, false, 0);
                res.Hits.Add(new Hit { R = new RectangleF(cx[4], y, cx[5] - cx[4], h), Id = "q:" + n, Text = Qty(l.Qty) });
                if (!string.IsNullOrEmpty(l.CustomId)) res.Hits.Add(new Hit { R = new RectangleF(cx[2], y, cx[4] - cx[2], h), Id = "c:" + n, Kind = "custom" });
                res.Hits.Add(new Hit { R = new RectangleF(cx[5], y, cx[6] - cx[5], h), Id = "m:" + n, Text = l.Material ?? "" });
                res.Hits.Add(new Hit { R = new RectangleF(cx[6], y, cx[7] - cx[6], h), Id = "g:" + n, Text = l.ProductGroup ?? "" });

                if (internalCols)
                {
                    var fill = Color.FromArgb(0xF2, 0xF2, 0xF2);
                    string[] iv = { (l.Discount * 100).ToString("0.##", U.TR) + " %", l.Kod + (dup.Contains(l.Kod) ? " · " + l.GrupAdi : ""), m.Money(l.Mat), m.Money(l.Isc), m.Money(l.Nihai), U.Pct(l.Kar) };
                    for (int i = 0; i < 6; i++)
                    {
                        var r = new RectangleF(ic[i], y, ic[i + 1] - ic[i], h);
                        Box(g, r, fill);
                        Txt(g, iv[i], F(8), Color.Black, r, StringAlignment.Center, StringAlignment.Center, false, 2);
                    }
                    res.Hits.Add(new Hit { R = new RectangleF(ic[0], y, ic[1] - ic[0], h), Id = "d:" + n, Text = (l.Discount * 100).ToString("0.##", U.TR) });
                }
                y += h;
                res.Breaks.Add(y);
            }

            // ---------------- TOPLAMLAR (satır 20-22, h=27) ----------------
            float totTop = y; const float th = 27;
            Box(g, new RectangleF(cx[0], totTop, cx[7] - cx[0], th * 3));
            string[] tl = { m.L("sumTotal"), "%" + (m.KdvRate * 100).ToString("0.##", U.TR) + " " + m.L("vat"), m.L("grand") };
            double[] tv = { m.Toplam, m.Kdv, m.Genel };
            for (int i = 0; i < 3; i++)
            {
                float ty = totTop + i * th;
                Box(g, new RectangleF(cx[7], ty, cx[9] - cx[7], th));
                Box(g, new RectangleF(cx[9], ty, cx[10] - cx[9], th));
                Txt(g, tl[i], F(9), TextC, new RectangleF(cx[7], ty, cx[9] - cx[7], th), StringAlignment.Center);
                Txt(g, m.Money(tv[i]), F(9), TextC, new RectangleF(cx[9], ty, cx[10] - cx[9], th), StringAlignment.Center, StringAlignment.Center, false, 0);
            }
            if (internalCols)
            {
                // maliyet toplamları: ilgili sütunların tam altında, aynı kutu tasarımıyla
                Box(g, new RectangleF(ic[0], totTop, ic[2] - ic[0], th));
                Txt(g, "TOPLAM", F(9), TextC, new RectangleF(ic[0], totTop, ic[2] - ic[0], th), StringAlignment.Center);
                double[] cs = { m.Mat, m.Isc, m.Nihai };
                for (int i = 0; i < 3; i++)
                {
                    var r = new RectangleF(ic[2 + i], totTop, ic[3 + i] - ic[2 + i], th);
                    Box(g, r); Txt(g, m.Money(cs[i]), F(9), TextC, r, StringAlignment.Center, StringAlignment.Center, false, 0);
                }
                var rk = new RectangleF(ic[5], totTop, ic[6] - ic[5], th);
                Box(g, rk); Txt(g, U.Pct(m.Kar), F(9), TextC, rk, StringAlignment.Center, StringAlignment.Center, false, 0);
            }

            // silik geniş logo (Not alanının üstünde, yazdırılan alan genişliğinde)
            float wideTop = totTop + 22, wideH = 158;
            using (var at = Alpha(s.WideLogoAlpha / 100f))
                DrawImg(g, res, "wide", "Not üstü silik logo", s.WideLogo, new RectangleF(cx[0] + 10, wideTop, printW - 20, wideH), s.WideLogoAlpha / 100f);
            y = totTop + th * 3;
            res.Breaks.Add(y);

            // ---------------- NOT (satır 23-24) ----------------
            Box(g, new RectangleF(cx[0], y, printW, 41));
            Txt(g, m.L("note"), F(9), TextC, new RectangleF(cx[1] - 3, y, 200, 41), StringAlignment.Near);
            y += 41;
            res.Breaks.Add(y);
            string noteAll = m.Note ?? "";
            foreach (var ex in m.ExtraTexts) noteAll += "\n\n" + ex;
            float nh = Math.Max(108f, g.MeasureString(noteAll, F(9), (int)(printW - cx[1] - 12)).Height + 20);
            Box(g, new RectangleF(cx[0], y, printW, nh));
            Txt(g, noteAll, F(9), TextC, new RectangleF(cx[1] - 3, y, printW - cx[1], nh), StringAlignment.Near);
            res.Hits.Add(new Hit { R = new RectangleF(cx[0], y, printW, nh), Id = "note", Kind = "multi", Text = m.Note ?? "" });
            y += nh;
            Box(g, new RectangleF(cx[0], y, printW, 4), BandFill);
            y += 4;
            res.Breaks.Add(y);

            // ---------------- ALT GÖRSEL / İKON ŞERİDİ (satır 26) ----------------
            float fh = 62;
            Box(g, new RectangleF(cx[0], y, printW, fh));
            res.FooterTop = y;
            if (!DrawFooterImages(g, res, cx[0], y, fh, printW) && s.FooterImages.Count == 0)
                Txt(g, "(Alt görsel yok — Ayarlar > Görseller'den ekleyin)", F(8, false), Color.Gray, new RectangleF(cx[0], y, printW, fh), StringAlignment.Center);
            res.Hits.Add(new Hit { R = new RectangleF(cx[0], y, printW, fh), Id = "footer", Kind = "footer" });
            y += fh;
            res.Breaks.Add(y);
            res.Height = y + 1;
            DrawExtras(g, res);
            return res;
        }

        /// <summary>Ekran için tek parça bitmap üretir.</summary>
        public static Bitmap RenderBitmap(SheetModel m, bool internalCols, float scale, out RenderResult res)
        {
            RenderResult measure;
            using (var tb = new Bitmap(1, 1)) using (var tg = Graphics.FromImage(tb)) measure = Draw(tg, m, internalCols);
            int w = (int)Math.Ceiling(measure.Width * scale) + 2, h = (int)Math.Ceiling(measure.Height * scale) + 2;
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.ScaleTransform(scale, scale);
                res = Draw(g, m, internalCols);
            }
            return bmp;
        }

        /// <summary>PDF: sadece B-K alanı, satır sınırlarından bölünerek A4 portre sayfalara; her kenarda yaklaşık 8 mm boşluk bırakılır.</summary>
        public static List<Bitmap> RenderPdfPages(SheetModel m)
        {
            const float scale = 2.0f;
            RenderResult res;
            using (var full = RenderBitmap(m, false, scale, out res))
            {
                int cw = Math.Min((int)Math.Ceiling(res.PrintWidth * scale) + 2, full.Width);   // içerik genişliği
                int mpx = (int)Math.Round(cw * 8.0 / 194.0);                                    // 8 mm (A4 210 mm - 2x8 mm = 194 mm içerik)
                int pw = cw + 2 * mpx;
                int ph = (int)(pw * 297.0 / 210.0);
                int usable = ph - 2 * mpx;                                                       // üst/alt boşluk düşülmüş yükseklik
                var pages = new List<Bitmap>();
                float start = 0, totalH = res.Height;
                var breaks = res.Breaks.Where(b => b > 0).Distinct().OrderBy(b => b).ToList();
                while (start < totalH - 1)
                {
                    float limit = start + usable / scale;
                    float end = limit >= totalH ? totalH : breaks.Where(b => b > start + 1 && b <= limit).DefaultIfEmpty(limit).Max();
                    int sy = (int)(start * scale), hh = Math.Min((int)Math.Ceiling((end - start) * scale), full.Height - sy);
                    var page = new Bitmap(pw, ph, PixelFormat.Format24bppRgb);
                    using (var g = Graphics.FromImage(page))
                    {
                        g.Clear(Color.White);
                        g.InterpolationMode = InterpolationMode.NearestNeighbor;
                        g.DrawImage(full, new Rectangle(mpx, mpx, cw, hh), new Rectangle(0, sy, cw, hh), GraphicsUnit.Pixel);
                    }
                    pages.Add(page);
                    if (end <= start) break;
                    start = end;
                }
                return pages;
            }
        }
    }
}
