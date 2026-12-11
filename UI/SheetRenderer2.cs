using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>Online Satış Formu ve SSH (Teknik Servis) formu çizimleri — ilgili Excel dosyalarındaki yerleşim birebir alınmıştır.</summary>
    public static partial class SheetRenderer
    {
        static readonly float[] OnlineIntW = { 120, 70, 100, 100, 110, 70 };                 // ürün kodu, iskonto, malzeme, işçilik, nihai, kar
        static readonly float[] SshColW = { 30, 148, 104, 199, 64, 99, 145, 86, 99, 75 };     // B..K (SSH Excel genişlikleri)
        static readonly float[] SshIntW = { 100, 80, 80, 80, 80, 80, 80, 90, 60, 90, 80, 90, 70 };

        static float[] Cum(float[] w) { var c = new float[w.Length + 1]; for (int i = 0; i < w.Length; i++) c[i + 1] = c[i] + w[i]; return c; }

        /// <summary>Satır 1 (logolar + adres) ve satır 2 (başlık + tarih). Dönüş: sonraki satırın y'si.</summary>
        static float HeaderTop(Graphics g, SheetModel m, RenderResult res, float[] cx)
        {
            var s = App.Settings; float y = 0;
            Box(g, new RectangleF(cx[0], y, cx[2] - cx[0], 70)); Box(g, new RectangleF(cx[2], y, cx[8] - cx[2], 70)); Box(g, new RectangleF(cx[8], y, cx[10] - cx[8], 70));
            DrawImg(g, res, "logoL", "Sol logo", s.LeftLogo, new RectangleF(cx[0] + 8, y + 6, cx[2] - cx[0] - 16, 58), -1f);
            DrawImg(g, res, "logoR", "Sağ logo", s.RightLogo, new RectangleF(cx[8] + 8, y + 6, cx[10] - cx[8] - 16, 58), -1f);
            Txt(g, m.CompanyText, F(8), TextC, new RectangleF(cx[2], y, cx[8] - cx[2], 70), StringAlignment.Near, StringAlignment.Center, true, 8);
            y += 70;
            Box(g, new RectangleF(cx[0], y, cx[8] - cx[0], 55));
            Txt(g, m.L("title"), F(20), TextC, new RectangleF(cx[0], y, cx[8] - cx[0], 55), StringAlignment.Center);
            Box(g, new RectangleF(cx[8], y, cx[9] - cx[8], 55)); Box(g, new RectangleF(cx[9], y, cx[10] - cx[9], 55));
            Txt(g, m.L("date"), F(8), TextC, new RectangleF(cx[8], y, cx[9] - cx[8], 55), StringAlignment.Near);
            Txt(g, m.Date.ToString("dd.MM.yyyy"), F(8), Color.Black, new RectangleF(cx[9], y, cx[10] - cx[9], 55), StringAlignment.Center);
            return y + 55;
        }

        /// <summary>3 satırlık müşteri/satış yöneticisi bloğu (Online ve SSH ortak). Dönüş: blok sonu y.</summary>
        static float HeaderRows3(Graphics g, SheetModel m, RenderResult res, float[] cx, float y, bool ssh)
        {
            const float rh = 33;
            string[] lk = ssh ? new[] { "projectName", "authorized", "telMail" } : new[] { "projectName", "authorized", "email" };
            string[] rl = { "salesManager", "tel", "email" };
            string[] rv = { m.SatisYoneticisi, m.SatisTel, m.SatisEposta };
            for (int i = 0; i < 3; i++)
            {
                float ry = y + i * rh;
                Box(g, new RectangleF(cx[0], ry, cx[2] - cx[0], rh)); Txt(g, m.L(lk[i]), F(8), TextC, new RectangleF(cx[0], ry, cx[2] - cx[0], rh), StringAlignment.Near);
                if (ssh && i == 2)
                {   // D5: telefon, E5: e-posta
                    Box(g, new RectangleF(cx[2], ry, cx[3] - cx[2], rh)); Box(g, new RectangleF(cx[3], ry, cx[4] - cx[3], rh));
                    Txt(g, m.MusteriTel, F(8), TextC, new RectangleF(cx[2], ry, cx[3] - cx[2], rh), StringAlignment.Center);
                    Txt(g, m.MusteriEposta, F(8), TextC, new RectangleF(cx[3], ry, cx[4] - cx[3], rh), StringAlignment.Center);
                    res.Hits.Add(new Hit { R = new RectangleF(cx[2], ry, cx[3] - cx[2], rh), Id = "f:tel", Text = m.MusteriTel ?? "" });
                    res.Hits.Add(new Hit { R = new RectangleF(cx[3], ry, cx[4] - cx[3], rh), Id = "f:mail", Text = m.MusteriEposta ?? "" });
                }
                else
                {
                    string v = i == 0 ? m.ProjeAdi : i == 1 ? m.Yetkili : m.MusteriEposta;
                    Box(g, new RectangleF(cx[2], ry, cx[4] - cx[2], rh)); Txt(g, v, F(8), TextC, new RectangleF(cx[2], ry, cx[4] - cx[2], rh), StringAlignment.Center);
                    res.Hits.Add(new Hit { R = new RectangleF(cx[2], ry, cx[4] - cx[2], rh), Id = i == 0 ? "f:proj" : i == 1 ? "f:auth" : "f:mail", Text = v ?? "" });
                }
                Box(g, new RectangleF(cx[4], ry, cx[8] - cx[4], rh)); Txt(g, m.L(rl[i]), F(8), TextC, new RectangleF(cx[4], ry, cx[8] - cx[4], rh), StringAlignment.Near);
                Box(g, new RectangleF(cx[8], ry, cx[10] - cx[8], rh)); Txt(g, rv[i], F(8), TextC, new RectangleF(cx[8], ry, cx[10] - cx[8], rh), StringAlignment.Near);
            }
            res.Hits.Add(new Hit { R = new RectangleF(cx[8], y, cx[10] - cx[8], rh), Id = "f:sales", Kind = "combo", Text = m.SatisYoneticisi ?? "" });
            return y + rh * 3;
        }

        /// <summary>NOT alanı + gri bant + alt görsel şeridi (+ SSH form kodu). Dönüş: son y.</summary>
        static float DrawNoteFooter(Graphics g, SheetModel m, RenderResult res, float[] cx, float y, Color band, bool formCode)
        {
            var s = App.Settings; float printW = cx[cx.Length - 1];
            Box(g, new RectangleF(cx[0], y, printW, 41));
            Txt(g, m.L("note"), F(9), TextC, new RectangleF(cx[1] - 3, y, 200, 41), StringAlignment.Near);
            y += 41; res.Breaks.Add(y);
            string noteAll = m.Note ?? ""; foreach (var ex in m.ExtraTexts) noteAll += "\n\n" + ex;
            float nh = Math.Max(108f, g.MeasureString(noteAll, F(9), (int)(printW - cx[1] - 12)).Height + 20);
            Box(g, new RectangleF(cx[0], y, printW, nh));
            Txt(g, noteAll, F(9), TextC, new RectangleF(cx[1] - 3, y, printW - cx[1], nh), StringAlignment.Near);
            res.Hits.Add(new Hit { R = new RectangleF(cx[0], y, printW, nh), Id = "note", Kind = "multi", Text = m.Note ?? "" });
            y += nh;
            Box(g, new RectangleF(cx[0], y, printW, 4), band); y += 4; res.Breaks.Add(y);

            float fh = 62;
            Box(g, new RectangleF(cx[0], y, printW, fh));
            res.FooterTop = y;
            if (!DrawFooterImages(g, res, cx[0], y, fh, printW) && s.FooterImages.Count == 0)
                Txt(g, "(Alt görsel yok — Ayarlar > Görseller'den ekleyin)", F(8, false), Color.Gray, new RectangleF(cx[0], y, printW, fh), StringAlignment.Center);
            if (formCode && !string.IsNullOrEmpty(m.FormCode))
                Txt(g, m.FormCode, F(6, false), Color.Black, new RectangleF(cx[0], y, printW, fh), StringAlignment.Far, StringAlignment.Far, false, 4);
            res.Hits.Add(new Hit { R = new RectangleF(cx[0], y, printW, fh), Id = "footer", Kind = "footer" });
            y += fh; res.Breaks.Add(y);
            return y;
        }

        // =====================================================================
        //  ONLINE SATIŞ FORMU
        // =====================================================================
        static RenderResult DrawOnline(Graphics g, SheetModel m, bool internalCols)
        {
            var s = App.Settings; noBorders = m.NoBorders;
            var res = new RenderResult();
            float[] cx = Cum(ColW); float printW = cx[ColW.Length]; res.PrintWidth = printW;
            float ix0 = printW + Gap; var ic = Cum(OnlineIntW); for (int i = 0; i < ic.Length; i++) ic[i] += ix0;
            res.Width = internalCols ? ic[OnlineIntW.Length] : printW;
            g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            float y = HeaderTop(g, m, res, cx);
            y = HeaderRows3(g, m, res, cx, y, false);
            res.Breaks.Add(y);
            // satır 6: boş ayraç (sadece yan çizgiler)
            if (!noBorders) { g.DrawLine(Pens.Black, cx[0], y, cx[0], y + 18); g.DrawLine(Pens.Black, cx[10], y, cx[10], y + 18); }
            y += 18;

            // satır 7: tablo başlığı (45)
            string[] hk = { "colNo", "colImage", "colCode", "colDesc", "colQty", "colList", "colDisc", "colVat", "colUnitVat", "colTotal" };
            for (int i = 0; i < 10; i++)
            {
                var r = new RectangleF(cx[i], y, cx[i + 1] - cx[i], 45);
                Box(g, r, HeadFill);
                string t = m.L(hk[i]);
                Txt(g, t, F(6.5f), Color.Black, r, StringAlignment.Center, StringAlignment.Center, true, 1);
            }
            if (internalCols)
            {
                string[] ih = { "ÜRÜN KODU", "İSKONTO", "MALZEME", "İŞÇİLİK", "NİHAİ MALİYET", "KAR" };
                for (int i = 0; i < 6; i++) { var r = new RectangleF(ic[i], y, ic[i + 1] - ic[i], 45); Box(g, r, Color.FromArgb(0x5A, 0x5A, 0x64)); Txt(g, ih[i], F(7.5f), Color.White, r, StringAlignment.Center, StringAlignment.Center, true, 1); }
            }
            y += 45;
            Box(g, new RectangleF(cx[0], y, printW, 4), BandFill); y += 4; res.Breaks.Add(y);

            // silik ikonlar tablo gövdesinin üstünde
            float bodyTop = y;
            using (var at = Alpha(s.WatermarkAlpha / 100f))
            {
                DrawImg(g, res, "wm1", "Silik ikon 1", s.Watermark1, new RectangleF(cx[1] + 69, bodyTop + 8, cx[3] + 56 - (cx[1] + 69), 164), s.WatermarkAlpha / 100f);
                DrawImg(g, res, "wm2", "Silik ikon 2", s.Watermark2, new RectangleF(cx[3] + 108, bodyTop + 8, cx[5] + 81 - (cx[3] + 108), 164), s.WatermarkAlpha / 100f);
                DrawImg(g, res, "wm3", "Silik ikon 3", s.Watermark3, new RectangleF(cx[6] + 59, bodyTop + 8, cx[8] + 73 - (cx[6] + 59), 164), s.WatermarkAlpha / 100f);
            }

            Font fp = F(7);
            for (int n = 0; n < m.Lines.Count; n++)
            {
                var l = m.Lines[n];
                string desc = l.Tanim + (string.IsNullOrEmpty(l.Renk) ? "" : " / " + l.Renk);
                float textH = g.MeasureString(desc, fp, (int)(cx[4] - cx[3] - 6)).Height;
                float h = Math.Max(80f, textH + 12);
                for (int i = 0; i < 10; i++) Box(g, new RectangleF(cx[i], y, cx[i + 1] - cx[i], h));
                Txt(g, (n + 1).ToString(), fp, Color.Black, new RectangleF(cx[0], y, cx[1] - cx[0], h), StringAlignment.Center, StringAlignment.Center, false, 0);
                var pim = LineImage(l);
                if (pim != null) DrawFit(g, pim, new RectangleF(cx[1] + 10, y + 4, cx[2] - cx[1] - 20, h - 8));
                Txt(g, l.Disp, fp, Color.Black, new RectangleF(cx[2], y, cx[3] - cx[2], h), StringAlignment.Near);
                Txt(g, desc, fp, Color.Black, new RectangleF(cx[3], y, cx[4] - cx[3], h), StringAlignment.Near);
                Txt(g, Qty(l.Qty), fp, Color.Black, new RectangleF(cx[4], y, cx[5] - cx[4], h), StringAlignment.Center, StringAlignment.Center, false, 0);
                double[] vv = { l.List, l.Unit, l.KdvUnit, l.UnitInc, l.Total };
                for (int i = 0; i < 5; i++) Txt(g, m.Money(vv[i]), fp, Color.Black, new RectangleF(cx[5 + i], y, cx[6 + i] - cx[5 + i], h), StringAlignment.Far, StringAlignment.Center, false, 6);
                res.Hits.Add(new Hit { R = new RectangleF(cx[4], y, cx[5] - cx[4], h), Id = "q:" + n, Text = Qty(l.Qty) });
                if (!string.IsNullOrEmpty(l.CustomId)) res.Hits.Add(new Hit { R = new RectangleF(cx[2], y, cx[4] - cx[2], h), Id = "c:" + n, Kind = "custom" });
                if (internalCols)
                {
                    string[] iv = { l.Kod, (l.Discount * 100).ToString("0.##", U.TR) + " %", m.Money(l.Mat), m.Money(l.Isc), m.Money(l.Nihai), U.Pct(l.Kar) };
                    for (int i = 0; i < 6; i++) { var r = new RectangleF(ic[i], y, ic[i + 1] - ic[i], h); Box(g, r, Color.FromArgb(0xF2, 0xF2, 0xF2)); Txt(g, iv[i], F(i == 0 ? 6.5f : 8), Color.Black, r, StringAlignment.Center, StringAlignment.Center, i != 0, 2); }
                    res.Hits.Add(new Hit { R = new RectangleF(ic[1], y, ic[2] - ic[1], h), Id = "d:" + n, Text = (l.Discount * 100).ToString("0.##", U.TR) });
                }
                y += h; res.Breaks.Add(y);
            }

            // toplamlar: ARA TOPLAM / % KDV / TOPLAM
            float totTop = y; const float th = 27;
            Box(g, new RectangleF(cx[0], totTop, cx[7] - cx[0], th * 3));
            string[] tl = { m.L("sumTotal"), "% " + (m.KdvRate * 100).ToString("0.##", U.TR) + " " + m.L("vat"), m.L("grand") };
            double[] tv = { m.Toplam, m.Kdv, m.Genel };
            for (int i = 0; i < 3; i++)
            {
                float ty = totTop + i * th;
                Box(g, new RectangleF(cx[7], ty, cx[9] - cx[7], th)); Box(g, new RectangleF(cx[9], ty, cx[10] - cx[9], th));
                Txt(g, tl[i], F(9), TextC, new RectangleF(cx[7], ty, cx[9] - cx[7], th), StringAlignment.Center);
                Txt(g, m.Money(tv[i]), F(9), TextC, new RectangleF(cx[9], ty, cx[10] - cx[9], th), StringAlignment.Far, StringAlignment.Center, false, 6);
            }
            if (internalCols)
            {
                var r0 = new RectangleF(ic[0], totTop, ic[1] - ic[0], th); Box(g, r0); Txt(g, "GENEL TOPLAM", F(8), TextC, r0, StringAlignment.Center, StringAlignment.Center, false, 1);
                var r1 = new RectangleF(ic[1], totTop, ic[2] - ic[1], th); Box(g, r1); Txt(g, (m.AvgDisc * 100).ToString("0.##", U.TR) + " %", F(9), TextC, r1, StringAlignment.Center, StringAlignment.Center, false, 1);
                double[] cs = { m.Mat, m.Isc, m.Nihai };
                for (int i = 0; i < 3; i++) { var r = new RectangleF(ic[2 + i], totTop, ic[3 + i] - ic[2 + i], th); Box(g, r); Txt(g, m.Money(cs[i]), F(9), TextC, r, StringAlignment.Center, StringAlignment.Center, false, 0); }
                var rk = new RectangleF(ic[5], totTop, ic[6] - ic[5], th); Box(g, rk); Txt(g, U.Pct(m.Kar), F(9), TextC, rk, StringAlignment.Center, StringAlignment.Center, false, 0);
            }
            using (var at = Alpha(s.WideLogoAlpha / 100f))
                DrawImg(g, res, "wide", "Not üstü silik logo", s.WideLogo, new RectangleF(cx[0] + 10, totTop + 22, printW - 20, 158), s.WideLogoAlpha / 100f);
            y = totTop + th * 3; res.Breaks.Add(y);

            y = DrawNoteFooter(g, m, res, cx, y, BandFill, false);
            res.Height = y + 1;
            DrawExtras(g, res);
            return res;
        }

        // =====================================================================
        //  SSH (TEKNİK SERVİS) FORMU
        // =====================================================================
        static RenderResult DrawSsh(Graphics g, SheetModel m, bool internalCols)
        {
            var s = App.Settings; noBorders = m.NoBorders;
            var res = new RenderResult();
            float[] cx = Cum(SshColW); float printW = cx[SshColW.Length]; res.PrintWidth = printW;
            float ix0 = printW + Gap; var ic = Cum(SshIntW); for (int i = 0; i < ic.Length; i++) ic[i] += ix0;
            res.Width = internalCols ? ic[SshIntW.Length] : printW;
            g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            float y = HeaderTop(g, m, res, cx);
            y = HeaderRows3(g, m, res, cx, y, true);
            res.Breaks.Add(y);

            // satır 6: TEKNİK SERVİS RAPORU başlığı (12pt)
            float repTop = y;
            Box(g, new RectangleF(cx[0], y, printW, 33));
            Txt(g, m.L("reportTitle"), F(12), TextC, new RectangleF(cx[0], y, printW, 33), StringAlignment.Center);
            y += 33;
            // satır 7-10: rapor alanı (yazılabilir): 134 + 3 x 31
            float repH = 134 + 31 * 3;
            using (var at = Alpha(s.WatermarkAlpha / 100f))
            {
                DrawImg(g, res, "wm1", "Silik ikon 1", s.Watermark1, new RectangleF(cx[1] + 37, repTop + 18, cx[3] + 5 - (cx[1] + 37), 175), s.WatermarkAlpha / 100f);
                DrawImg(g, res, "wm2", "Silik ikon 2", s.Watermark2, new RectangleF(cx[3] + 76, repTop + 18, cx[5] + 34 - (cx[3] + 76), 175), s.WatermarkAlpha / 100f);
                DrawImg(g, res, "wm3", "Silik ikon 3", s.Watermark3, new RectangleF(cx[6] + 8, repTop + 18, cx[7] + 63 - (cx[6] + 8), 175), s.WatermarkAlpha / 100f);
            }
            Box(g, new RectangleF(cx[0], y, printW, repH));
            Txt(g, m.Report, F(9), TextC, new RectangleF(cx[0], y, printW, repH), StringAlignment.Near, StringAlignment.Near, true, 8);
            res.Hits.Add(new Hit { R = new RectangleF(cx[0], y, printW, repH), Id = "report", Kind = "multi", Text = m.Report ?? "" });
            y += repH; res.Breaks.Add(y);

            // dahili oranlar (Yönetim / Nakliye / Montaj) — başlığın hemen üstünde, sadece ekranda
            if (internalCols)
            {
                string[] pl = { "Yönetim", "Nakliye", "Montaj" }; double[] pv = { m.Yonetim, m.NakliyeOran, m.MontajOran }; string[] pid = { "yon", "nak", "mon" };
                for (int i = 0; i < 3; i++)
                {
                    var r = new RectangleF(ic[4 + i], y, ic[5 + i] - ic[4 + i], 26);
                    Box(g, r, Color.FromArgb(0xFF, 0xF2, 0xCC)); Txt(g, pl[i] + " %" + (pv[i] * 100).ToString("0.##", U.TR), F(8), Color.Black, r, StringAlignment.Center, StringAlignment.Center, false, 1);
                    res.Hits.Add(new Hit { R = r, Id = pid[i], Text = (pv[i] * 100).ToString("0.##", U.TR) });
                }
            }
            y += 26;

            // satır 11: tablo başlığı (51)
            string[] hk = { "colNo", "colImage", "colCode", "colDesc", "colQty" };
            for (int i = 0; i < 5; i++) { var r = new RectangleF(cx[i], y, cx[i + 1] - cx[i], 51); Box(g, r, HeadFill); Txt(g, m.L(hk[i]), F(8), TextC, r, StringAlignment.Center, StringAlignment.Center, true, 1); }
            var rg = new RectangleF(cx[5], y, cx[7] - cx[5], 51); Box(g, rg, HeadFill); Txt(g, m.L("colUnit"), F(8), TextC, rg, StringAlignment.Center, StringAlignment.Center, true, 1);
            var rt = new RectangleF(cx[7], y, cx[10] - cx[7], 51); Box(g, rt, HeadFill); Txt(g, m.L("colTotal"), F(8), TextC, rt, StringAlignment.Center, StringAlignment.Center, true, 1);
            if (internalCols)
            {
                string[] ih = { "Ürün Kodu", "Malzeme", "İşçilik", "Ham Mlyt", "Yönetim", "Nakliye", "Montaj", "Nihai Mlyt", "Kar %", "Birim Fiyat", "Bayi İskontosu", "Bayi Alış", "Net Kar" };
                for (int i = 0; i < ih.Length; i++) { var r = new RectangleF(ic[i], y, ic[i + 1] - ic[i], 51); Box(g, r, Color.FromArgb(0x5A, 0x5A, 0x64)); Txt(g, ih[i], F(7.5f), Color.White, r, StringAlignment.Center, StringAlignment.Center, true, 1); }
            }
            y += 51;
            Color grey = Color.FromArgb(0x80, 0x80, 0x80);
            Box(g, new RectangleF(cx[0], y, printW, 4), BandFill); y += 4; res.Breaks.Add(y);

            Font fp = F(7);
            for (int n = 0; n < m.Lines.Count; n++)
            {
                var l = m.Lines[n];
                float textH = g.MeasureString(l.Tanim, fp, (int)(cx[4] - cx[3] - 6)).Height;
                float h = Math.Max(29f, textH + 8);
                Box(g, new RectangleF(cx[0], y, printW, h));
                for (int i = 1; i < 10; i++) if (i != 6 && i != 8 && i != 9 && !noBorders) g.DrawLine(Pens.Black, cx[i], y, cx[i], y + h);
                if (!noBorders) g.DrawLine(Pens.Black, cx[7], y, cx[7], y + h);
                Txt(g, (n + 1).ToString(), fp, TextC, new RectangleF(cx[0], y, cx[1] - cx[0], h), StringAlignment.Near, StringAlignment.Center, false, 3);
                var pim = LineImage(l);
                if (pim != null) DrawFit(g, pim, new RectangleF(cx[1] + 4, y + 2, cx[2] - cx[1] - 8, h - 4));
                Txt(g, l.Disp, fp, Color.Black, new RectangleF(cx[2], y, cx[3] - cx[2], h), StringAlignment.Near);
                Txt(g, l.Tanim, fp, Color.Black, new RectangleF(cx[3], y, cx[4] - cx[3], h), StringAlignment.Center);
                Txt(g, Qty(l.Qty), fp, TextC, new RectangleF(cx[4], y, cx[5] - cx[4], h), StringAlignment.Center, StringAlignment.Center, false, 0);
                Txt(g, m.Money(l.Unit), fp, Color.Black, new RectangleF(cx[5], y, cx[7] - cx[5], h), StringAlignment.Center, StringAlignment.Center, false, 0);
                Txt(g, m.Money(l.Total), fp, TextC, new RectangleF(cx[7], y, cx[10] - cx[7], h), StringAlignment.Center, StringAlignment.Center, false, 0);
                res.Hits.Add(new Hit { R = new RectangleF(cx[4], y, cx[5] - cx[4], h), Id = "q:" + n, Text = Qty(l.Qty) });
                if (!string.IsNullOrEmpty(l.CustomId)) res.Hits.Add(new Hit { R = new RectangleF(cx[2], y, cx[4] - cx[2], h), Id = "c:" + n, Kind = "custom" });
                if (internalCols)
                {
                    string[] iv = { l.Kod, m.Money(l.Mat), m.Money(l.Isc), m.Money(l.Ham), m.Money(l.Yon), m.Money(l.Nak), m.Money(l.Mon), m.Money(l.Nihai),
                                    U.Pct(l.KarRate), m.Money(l.Unit), (l.Discount * 100).ToString("0.##", U.TR) + " %", m.Money(l.BayiAlis), U.Pct(l.NetKar) };
                    for (int i = 0; i < iv.Length; i++) { var r = new RectangleF(ic[i], y, ic[i + 1] - ic[i], h); Box(g, r, Color.FromArgb(0xF2, 0xF2, 0xF2)); Txt(g, iv[i], F(7.5f), Color.Black, r, StringAlignment.Center, StringAlignment.Center, false, 1); }
                    res.Hits.Add(new Hit { R = new RectangleF(ic[10], y, ic[11] - ic[10], h), Id = "x:" + n, Text = (l.Discount * 100).ToString("0.##", U.TR) });
                }
                y += h; res.Breaks.Add(y);
            }

            // toplamlar (satır 28-32, h=25): TUTAR / İSKONTO / ALT TOPLAM / KDV / GENEL TOPLAM
            const float th = 25;
            Box(g, new RectangleF(cx[0], y, cx[5] - cx[0], th * 5));
            string[] tl = { m.L("amount"), m.L("discount"), m.L("subtotal"), m.L("vat") + " %" + (m.KdvRate * 100).ToString("0.##", U.TR), m.L("grand") };
            double[] tv = { m.Toplam, -m.IskontoTutar, m.AltToplam, m.Kdv, m.Genel };
            for (int i = 0; i < 5; i++)
            {
                float ty = y + i * th;
                var rl = new RectangleF(cx[5], ty, cx[7] - cx[5], th); var rv = new RectangleF(cx[7], ty, cx[10] - cx[7], th);
                Box(g, rl); Box(g, rv);
                Txt(g, tl[i], F(8), Color.Black, rl, StringAlignment.Center, StringAlignment.Center, false, 2);
                Txt(g, m.Money(tv[i]), F(7), TextC, rv, StringAlignment.Center, StringAlignment.Center, false, 0);
            }
            // İskonto ve KDV oranı giriş alanları: yazdırılan alanda DEĞİL, sağdaki dahili alanda (ilgili satırların hizasında)
            if (internalCols)
            {
                Color inFill = Color.FromArgb(0xFF, 0xF2, 0xCC);
                string[] pl2 = { "İskonto %", "KDV %" }; double[] pv2 = { m.IskontoOran, m.KdvRate }; string[] pid2 = { "sshdisc", "sshkdv" }; float[] py = { y + th, y + th * 3 };
                for (int i = 0; i < 2; i++)
                {
                    var lb = new RectangleF(ic[0], py[i], ic[1] - ic[0], th); var vb = new RectangleF(ic[1], py[i], ic[2] - ic[1], th);
                    Box(g, lb, Color.FromArgb(0x5A, 0x5A, 0x64)); Txt(g, pl2[i], F(8), Color.White, lb, StringAlignment.Center, StringAlignment.Center, false, 1);
                    Box(g, vb, inFill); Txt(g, (pv2[i] * 100).ToString("0.##", U.TR) + " %", F(8), Color.Black, vb, StringAlignment.Center, StringAlignment.Center, false, 1);
                    res.Hits.Add(new Hit { R = vb, Id = pid2[i], Text = (pv2[i] * 100).ToString("0.##", U.TR) });
                }
            }
            y += th * 5; res.Breaks.Add(y);

            y = DrawNoteFooter(g, m, res, cx, y, grey, true);
            res.Height = y + 1;
            DrawExtras(g, res);
            return res;
        }
    }
}
