using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TeklifApp.UI;

namespace TeklifApp.Core
{
    /// <summary>Döküman indirme + Online/SSH Excel dışa aktarma.</summary>
    public static partial class OfferExport
    {
        /// <summary>
        /// Tekliftekileri ürünlerin dökümanlarını indirir: döküman linki + ürün kodunun ilk N hanesi (Ayarlar > Döküman anahtarı) + uzantı.
        /// Aynı grup koduna sahip ürünler tek dökümanı paylaşır; her döküman bir kez indirilir.
        /// Dönüş: "klasör|indirilen|bulunamayan|ürün sayısı".
        /// </summary>
        public static async Task<string> Docs(SheetModel m)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), SafeName(m.ProjeAdi) + "_Dokumanlar");
            Directory.CreateDirectory(dir);
            var s = App.Settings; int ok = 0, miss = 0, n = s.DocKeyLength;
            Func<string, string> key = c => (n > 0 && c.Length > n) ? c.Substring(0, n) : c;
            var codes = m.Lines.Where(l => string.IsNullOrEmpty(l.CustomId)).Select(l => (l.Disp ?? "").Trim()).Where(c => c != "").ToList();
            var keys = codes.Select(key).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            string ext = string.IsNullOrEmpty(s.DocSuffix) ? ".pdf" : s.DocSuffix;
            var tasks = keys.Select(async k =>
            {
                try
                {
                    using (var resp = await Net.Http.GetAsync(s.DocBaseUrl + k + s.DocSuffix).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode) { System.Threading.Interlocked.Increment(ref miss); return; }
                        var data = await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        File.WriteAllBytes(Path.Combine(dir, SafeName(k) + ext), data);
                        System.Threading.Interlocked.Increment(ref ok);
                    }
                }
                catch { System.Threading.Interlocked.Increment(ref miss); }
            });
            await Task.WhenAll(tasks).ConfigureAwait(false);
            return dir + "|" + ok + "|" + miss + "|" + codes.Count;
        }

        // ------------------------------------------------------------------ ortak yardımcılar
        static string XPath(SheetModel m, string ext) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), SafeName(m.ProjeAdi) + "_" + DateTime.Now.ToString("dd.MM.yyyy_HH.mm") + ext);

        static void LogosAndTitle(XSheet sh, SheetModel m, double[] px, int cL, int cR, Action<int, double> setH)
        {   // satır 1: logolar + adres, satır 2: başlık + tarih (iki form için ortak)
            var s = App.Settings;
            setH(1, 52.5);
            sh.Merge(1, 1, 1, 2, null, XlsxWriter.CELL_C); sh.Merge(1, 3, 1, 8, m.CompanyText, XlsxWriter.LABEL); sh.Merge(1, 9, 1, 10, null, XlsxWriter.CELL_C);
            string e1 = null, e2 = null; var lg1 = Vis("logoL") ? ReadFile(s.LeftLogo, out e1) : null; var lg2 = Vis("logoR") ? ReadFile(s.RightLogo, out e2) : null; e1 = e1 ?? "png"; e2 = e2 ?? "png";
            AddImage(sh, lg1, e1, px[1] + 4, 4, px[3] - px[1] - 8, 52.5 * 96 / 72 - 8);
            AddImage(sh, lg2, e2, px[9] + 4, 4, px[11] - px[9] - 8, 52.5 * 96 / 72 - 8);
            setH(2, 41.25);
            sh.Merge(2, 1, 2, 8, m.L("title"), XlsxWriter.TITLE); sh.Set(2, 9, m.L("date"), XlsxWriter.LABEL); sh.Set(2, 10, m.Date, XlsxWriter.DATE);
        }

        static void InfoRows(XSheet sh, SheetModel m, int r0, bool ssh, Action<int, double> setH)
        {
            string[] lk = ssh ? new[] { "projectName", "authorized", "telMail" } : new[] { "projectName", "authorized", "email" };
            string[] rl = { "salesManager", "tel", "email" }; string[] rv = { m.SatisYoneticisi, m.SatisTel, m.SatisEposta };
            string[] lv = { m.ProjeAdi, m.Yetkili, ssh ? m.MusteriTel : m.MusteriEposta };
            for (int i = 0; i < 3; i++)
            {
                int r = r0 + i; setH(r, 24.75);
                sh.Merge(r, 1, r, 2, m.L(lk[i]), XlsxWriter.LABEL);
                if (ssh && i == 2) { sh.Set(r, 3, m.MusteriTel, XlsxWriter.CELL_C); sh.Set(r, 4, m.MusteriEposta, XlsxWriter.CELL_C); }
                else sh.Merge(r, 3, r, 4, lv[i], XlsxWriter.CELL_C);
                sh.Merge(r, 5, r, 8, m.L(rl[i]), XlsxWriter.LABEL); sh.Merge(r, 9, r, 10, rv[i], XlsxWriter.LABEL);
            }
        }

        static int NoteFooter(XSheet sh, SheetModel m, double[] px, Dictionary<int, double> ry, int nr, Action<int, double> setH, bool band80)
        {
            var s = App.Settings;
            setH(nr, 30.75); sh.Merge(nr, 1, nr, 10, m.L("note"), XlsxWriter.LABEL);
            string noteAll = m.Note ?? ""; foreach (var ex in m.ExtraTexts) noteAll += "\n\n" + ex;
            setH(nr + 1, Math.Max(81, 12 * (noteAll.Split('\n').Length + 1))); sh.Merge(nr + 1, 1, nr + 1, 10, noteAll, XlsxWriter.NOTE);
            setH(nr + 2, 3); for (int c = 1; c <= 10; c++) sh.Set(nr + 2, c, null, XlsxWriter.BAND);
            int fr = nr + 3; setH(fr, 45); sh.Merge(fr, 1, fr, 10, band80 ? m.FormCode : null, XlsxWriter.CELL_C);
            var fimgs = s.FooterImages.Where(p => Vis("foot:" + p)).Select(p => { string x; var dd = ReadFile(p, out x); return Tuple.Create(dd, x); }).Where(t => t.Item1 != null).ToList();
            if (fimgs.Count > 0)
            {
                double slot = (px[11] - px[1] - 20) / fimgs.Count, hh = 45 * 96 / 72 - 8;
                for (int i = 0; i < fimgs.Count; i++) AddImage(sh, fimgs[i].Item1, fimgs[i].Item2, px[1] + 10 + i * slot, ry[fr] + 4, slot - 8, hh);
            }
            return fr;
        }

        // ------------------------------------------------------------------ ONLINE: formüllü Excel
        static string ExcelOnline(SheetModel m)
        {
            string path = XPath(m, ".xlsx");
            var sh = new XSheet { Name = "Teklif" };
            double[] w = { 3.5, 2.66, 20.5, 11, 27.5, 6.33, 13.5, 13.5, 13.5, 13.5, 14.66, 3.5, 21.83, 12.33, 11.16, 14, 15, 9, 1.66, 13, 13, 3, 14, 10 };
            for (int i = 0; i < w.Length; i++) sh.ColWidth[i] = w[i];
            double[] px = new double[w.Length + 1]; for (int i = 0; i < w.Length; i++) px[i + 1] = px[i] + Math.Truncate(w[i] * 7 + 5);
            double rowY = 0; var ry = new Dictionary<int, double>();
            Action<int, double> setH = (r, pt) => { sh.RowHeight[r] = pt; ry[r] = rowY; rowY += pt * 96 / 72; };
            int n = m.Lines.Count, first = 9, last = Math.Max(9, 8 + n);

            LogosAndTitle(sh, m, px, 0, 0, setH);
            InfoRows(sh, m, 3, false, setH);
            // parametreler (formüller bu hücrelere bağlıdır): Y2 faaliyet, Y3 nakliye, Y4 KDV
            sh.Set(2, 23, "Faaliyet", XlsxWriter.IHDR); sh.Set(2, 24, m.Faaliyet, XlsxWriter.PCT);
            sh.Set(3, 23, "Nakliye", XlsxWriter.IHDR); sh.Set(3, 24, m.NakliyeOran, XlsxWriter.PCT);
            sh.Set(4, 23, "KDV", XlsxWriter.IHDR); sh.Set(4, 24, m.KdvRate, XlsxWriter.PCT);
            setH(6, 13.5); setH(7, 33.75);
            string[] hk = { "colNo", "colImage", "colCode", "colDesc", "colQty", "colList", "colDisc", "colVat", "colUnitVat", "colTotal" };
            for (int i = 0; i < 10; i++) sh.Set(7, 1 + i, m.L(hk[i]), XlsxWriter.HDR);
            string[] ih = { "Ürün Kodu", "İskonto", "Malzeme", "İşçilik", "Nihai Maliyet", "Kar" };
            for (int i = 0; i < 6; i++) sh.Set(7, 12 + i, ih[i], XlsxWriter.IHDR);
            sh.Set(7, 19, "BİRİM MALZEME", XlsxWriter.IHDR); sh.Set(7, 20, "BİRİM İŞÇİLİK", XlsxWriter.IHDR);
            setH(8, 3); for (int c = 1; c <= 10; c++) sh.Set(8, c, null, XlsxWriter.BAND);

            int row = first;
            for (int i = 0; i < n; i++, row++)
            {
                var l = m.Lines[i]; setH(row, 60);
                sh.Set(row, 1, i + 1, XlsxWriter.INT); sh.Set(row, 2, null, XlsxWriter.CELL_C); sh.Set(row, 3, l.Disp, XlsxWriter.CELL_L);
                sh.Set(row, 4, l.Tanim + (string.IsNullOrEmpty(l.Renk) ? "" : " / " + l.Renk), XlsxWriter.CELL_L);
                sh.Set(row, 5, l.Qty, XlsxWriter.INT);
                sh.Set(row, 6, l.List, XlsxWriter.MONEY);
                sh.Set(row, 7, new XF("G" + row + "*(1-N" + row + ")", l.Unit), XlsxWriter.MONEY);
                sh.Set(row, 8, new XF("H" + row + "*$Y$4", l.KdvUnit), XlsxWriter.MONEY);
                sh.Set(row, 9, new XF("H" + row + "+I" + row, l.UnitInc), XlsxWriter.MONEY);
                sh.Set(row, 10, new XF("J" + row + "*F" + row, l.Total), XlsxWriter.MONEY);
                double um = l.Qty > 0 ? l.Mat / l.Qty : 0, ui = l.Qty > 0 ? l.Isc / l.Qty : 0;
                sh.Set(row, 12, l.Kod, XlsxWriter.CELL_C); sh.Set(row, 13, l.Discount, XlsxWriter.PCT);
                sh.Set(row, 14, new XF("T" + row + "*F" + row, l.Mat), XlsxWriter.MONEY);
                sh.Set(row, 15, new XF("U" + row + "*F" + row, l.Isc), XlsxWriter.MONEY);
                sh.Set(row, 16, new XF("(O" + row + "+P" + row + ")*(1+$Y$2+$Y$3)", l.Nihai), XlsxWriter.MONEY);
                sh.Set(row, 17, new XF("IF(Q" + row + "=0,0,(K" + row + "/(1+$Y$4))/Q" + row + "-1)", l.Kar), XlsxWriter.PCT);
                sh.Set(row, 19, um, XlsxWriter.MONEY); sh.Set(row, 20, ui, XlsxWriter.MONEY);
                string ext; var d = LineImg(l, out ext);
                AddImage(sh, d, ext, px[2] + 20, ry[row] + 4, px[3] - px[2] - 40, 60 * 96 / 72 - 8);
            }
            int tr0 = row;
            string[] tl = { m.L("sumTotal"), "% " + (m.KdvRate * 100).ToString("0.##", U.TR) + " " + m.L("vat"), m.L("grand") };
            object[] tv = { new XF("SUM(K" + first + ":K" + last + ")/(1+$Y$4)", m.Toplam), new XF("K" + tr0 + "*$Y$4", m.Kdv), new XF("K" + tr0 + "+K" + (tr0 + 1), m.Genel) };
            for (int i = 0; i < 3; i++)
            {
                int r = tr0 + i; setH(r, 20.25);
                if (i == 0) sh.Merge(r, 1, r + 2, 7, null, XlsxWriter.CELL_C);
                sh.Merge(r, 8, r, 9, tl[i], XlsxWriter.TOT); sh.Set(r, 10, tv[i], XlsxWriter.MONEY);
            }
            sh.Set(tr0, 12, "GENEL TOPLAM", XlsxWriter.TOT);
            sh.Set(tr0, 13, new XF("IFERROR(AVERAGE(N" + first + ":N" + last + "),0)", m.AvgDisc), XlsxWriter.PCT);
            sh.Set(tr0, 14, new XF("SUM(O" + first + ":O" + last + ")", m.Mat), XlsxWriter.MONEY);
            sh.Set(tr0, 15, new XF("SUM(P" + first + ":P" + last + ")", m.Isc), XlsxWriter.MONEY);
            sh.Set(tr0, 16, new XF("SUM(Q" + first + ":Q" + last + ")", m.Nihai), XlsxWriter.MONEY);
            sh.Set(tr0, 17, new XF("IF(Q" + tr0 + "=0,0,K" + tr0 + "/Q" + tr0 + "-1)", m.Kar), XlsxWriter.PCT);
            string we = null; var wide = Vis("wide") ? ReadFile(App.Settings.WideLogo, out we) : null; we = we ?? "png";
            AddImage(sh, wide, we, px[1] + 10, ry[tr0] + 4, px[10] - px[1] - 20, 20.25 * 3 * 96 / 72 - 8);
            NoteFooter(sh, m, px, ry, tr0 + 3, setH, false);
            XlsxWriter.Save(path, new List<XSheet> { sh }, "\"" + (m.Cur == "TL" ? "₺" : m.Cur == "USD" ? "$" : "€") + "\"#,##0.00", m.NoBorders);
            return path;
        }

        // ------------------------------------------------------------------ SSH: formüllü Excel
        static string ExcelSsh(SheetModel m)
        {
            string path = XPath(m, ".xlsx");
            var sh = new XSheet { Name = "Teklif" };
            double[] w = { 3.5, 3.66, 20.5, 14.16, 27.83, 8.5, 13.5, 20, 11.66, 13.5, 10, 3.5, 3, 12, 12, 12, 12, 12, 12, 12, 12, 9, 12, 12, 12, 12, 3, 3, 3, 12, 12, 10 };
            for (int i = 0; i < w.Length; i++) sh.ColWidth[i] = w[i];
            double[] px = new double[w.Length + 1]; for (int i = 0; i < w.Length; i++) px[i + 1] = px[i] + Math.Truncate(w[i] * 7 + 5);
            double rowY = 0; var ry = new Dictionary<int, double>();
            Action<int, double> setH = (r, pt) => { sh.RowHeight[r] = pt; ry[r] = rowY; rowY += pt * 96 / 72; };
            int n = m.Lines.Count, first = 13, last = Math.Max(13, 12 + n);

            LogosAndTitle(sh, m, px, 0, 0, setH);
            InfoRows(sh, m, 3, true, setH);
            setH(6, 24.75); sh.Merge(6, 1, 6, 10, m.L("reportTitle"), XlsxWriter.TITLE);
            setH(7, 100.5); setH(8, 23.25); setH(9, 23.25); setH(10, 23.25);
            sh.Merge(7, 1, 10, 10, m.Report, XlsxWriter.NOTE);
            // yönetim / nakliye / montaj oranları (R10:T10) ve kar aralıkları (kabuller)
            sh.Set(9, 17, "Yönetim", XlsxWriter.IHDR); sh.Set(9, 18, "Nakliye", XlsxWriter.IHDR); sh.Set(9, 19, "Montaj", XlsxWriter.IHDR);
            sh.Set(10, 17, m.Yonetim, XlsxWriter.PCT); sh.Set(10, 18, m.NakliyeOran, XlsxWriter.PCT); sh.Set(10, 19, m.MontajOran, XlsxWriter.PCT);
            setH(11, 38.25);
            sh.Set(11, 1, m.L("colNo"), XlsxWriter.HDR); sh.Set(11, 2, m.L("colImage"), XlsxWriter.HDR); sh.Set(11, 3, m.L("colCode"), XlsxWriter.HDR);
            sh.Set(11, 4, m.L("colDesc"), XlsxWriter.HDR); sh.Set(11, 5, m.L("colQty"), XlsxWriter.HDR);
            sh.Merge(11, 6, 11, 7, m.L("colUnit"), XlsxWriter.HDR); sh.Merge(11, 8, 11, 10, m.L("colTotal"), XlsxWriter.HDR);
            string[] ih = { "Ürün Kodu", "Malzeme", "İşçilik", "Ham Mlyt", "Yönetim", "Nakliye", "Montaj", "Nihai Mlyt", "Kar %", "Birim Fiyat", "Bayi İskontosu", "Bayi Alış", "Net Kar" };
            for (int i = 0; i < ih.Length; i++) sh.Set(11, 13 + i, ih[i], XlsxWriter.IHDR);
            sh.Set(11, 28, "Alt Sınır", XlsxWriter.IHDR); sh.Set(11, 29, "Üst Sınır", XlsxWriter.IHDR); sh.Set(11, 30, "Kar Oranı", XlsxWriter.IHDR);
            setH(12, 3); for (int c = 1; c <= 10; c++) sh.Set(12, c, null, XlsxWriter.BAND);
            for (int i = 0; i < m.Ranges.Count; i++)
            { sh.Set(13 + i, 28, m.Ranges[i].Lo, XlsxWriter.MONEY); sh.Set(13 + i, 29, m.Ranges[i].Hi, XlsxWriter.MONEY); sh.Set(13 + i, 30, m.Ranges[i].Rate, XlsxWriter.PCT); }
            int rc = m.Ranges.Count;

            int row = first;
            for (int i = 0; i < n; i++, row++)
            {
                var l = m.Lines[i]; setH(row, 21.75);
                // kar oranı: ham maliyetin düştüğü aralık (alt sınır dahil, üst sınır hariç; üst sınır 0 = sınırsız)
                string kar = "0";
                for (int k = rc - 1; k >= 0; k--)
                {
                    int rr = 13 + k;
                    string cond = "AND(Q" + row + ">=$AC$" + rr + ",OR($AD$" + rr + "<=0,Q" + row + "<$AD$" + rr + "))";
                    kar = "IF(" + cond + ",$AE$" + rr + "," + kar + ")";
                }
                sh.Set(row, 1, i + 1, XlsxWriter.INT); sh.Set(row, 2, null, XlsxWriter.CELL_C);
                sh.Set(row, 3, l.Disp, XlsxWriter.CELL_L); sh.Set(row, 4, l.Tanim, XlsxWriter.CELL_L); sh.Set(row, 5, l.Qty, XlsxWriter.INT);
                sh.Merge(row, 6, row, 7, new XF("W" + row, l.Unit), XlsxWriter.MONEY);
                sh.Merge(row, 8, row, 10, new XF("F" + row + "*G" + row, l.Total), XlsxWriter.MONEY);
                sh.Set(row, 13, l.Kod, XlsxWriter.CELL_C); sh.Set(row, 14, l.Mat, XlsxWriter.MONEY); sh.Set(row, 15, l.Isc, XlsxWriter.MONEY);
                sh.Set(row, 16, new XF("O" + row + "+P" + row, l.Ham), XlsxWriter.MONEY);
                sh.Set(row, 17, new XF("$Q" + row + "*R$10", l.Yon), XlsxWriter.MONEY);
                sh.Set(row, 18, new XF("$Q" + row + "*S$10", l.Nak), XlsxWriter.MONEY);
                sh.Set(row, 19, new XF("$Q" + row + "*T$10", l.Mon), XlsxWriter.MONEY);
                sh.Set(row, 20, new XF("SUM(Q" + row + ":T" + row + ")", l.Nihai), XlsxWriter.MONEY);
                sh.Set(row, 21, new XF(kar, l.KarRate), XlsxWriter.PCT);
                sh.Set(row, 22, new XF("U" + row + "*(1+V" + row + ")", l.Unit), XlsxWriter.MONEY);
                sh.Set(row, 23, l.Discount, XlsxWriter.PCT);
                sh.Set(row, 24, new XF("W" + row + "*(1-X" + row + ")", l.BayiAlis), XlsxWriter.MONEY);
                sh.Set(row, 25, new XF("IFERROR(Y" + row + "/U" + row + "-1,0)", l.NetKar), XlsxWriter.PCT);
                string ext; var d = LineImg(l, out ext);
                AddImage(sh, d, ext, px[2] + 4, ry[row] + 2, px[3] - px[2] - 8, 21.75 * 96 / 72 - 4);
            }
            int t0 = row;
            string[] tl = { m.L("amount"), m.L("discount"), m.L("subtotal"), m.L("vat"), m.L("grand") };
            object[] tv = {
                new XF("SUM(I" + first + ":I" + last + ")", m.Toplam),
                new XF("-I" + t0 + "*F" + (t0 + 1), -m.IskontoTutar),
                new XF("I" + t0 + "+I" + (t0 + 1), m.AltToplam),
                new XF("I" + (t0 + 2) + "*F" + (t0 + 3), m.Kdv),
                new XF("I" + (t0 + 2) + "+I" + (t0 + 3), m.Genel) };
            for (int i = 0; i < 5; i++)
            {
                int r = t0 + i; setH(r, 18.75);
                sh.Merge(r, 6, r, 7, tl[i], XlsxWriter.TOT); sh.Merge(r, 8, r, 10, tv[i], XlsxWriter.MONEY);
            }
            sh.Set(t0 + 1, 5, m.IskontoOran, XlsxWriter.PCT); sh.Set(t0 + 3, 5, m.KdvRate, XlsxWriter.PCT);
            sh.Merge(t0, 1, t0 + 4, 4, null, XlsxWriter.CELL_C);
            NoteFooter(sh, m, px, ry, t0 + 5, setH, true);
            XlsxWriter.Save(path, new List<XSheet> { sh }, "\"" + (m.Cur == "TL" ? "₺" : m.Cur == "USD" ? "$" : "€") + "\"#,##0.00", m.NoBorders);
            return path;
        }
    
        // ------------------------------------------------------------------ TEKLİF LİSTESİ (Tekliflerim sekmesindeki liste)
        static string Argb(Color c) { return "FF" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
        static Color Tint(Color c, double t) { return Color.FromArgb((int)(c.R * t + 255 * (1 - t)), (int)(c.G * t + 255 * (1 - t)), (int)(c.B * t + 255 * (1 - t))); }

        /// <summary>
        /// Listelenen tüm teklifleri, Tekliflerim'deki başlıklar ve durum renkleriyle Excel'e aktarır.
        /// rowColors: her satır için durum rengi (yoksa null); statusCol: durum sütununun indeksi; rightCols: sağa hizalı sütunlar.
        /// </summary>
        public static string ListExcel(string title, string info, string[] heads, float[] weights, List<string[]> rows, List<Color?> rowColors, int statusCol, int[] rightCols)
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Teklif_Listesi_" + DateTime.Now.ToString("dd.MM.yyyy_HH.mm") + ".xlsx");
            var distinct = rowColors.Where(c => c.HasValue).Select(c => c.Value.ToArgb()).Distinct().ToList();
            XlsxWriter.RowColors = distinct.Select(a => { var c = Color.FromArgb(a); return Tuple.Create(Argb(Tint(c, 0.22)), Argb(c)); }).ToList();
            try
            {
                var sh = new XSheet { Name = "Teklif Listesi" };
                for (int i = 0; i < heads.Length; i++) sh.ColWidth[i] = Math.Max(8, weights[i] * 1.7);
                sh.RowHeight[1] = 34; sh.RowHeight[4] = 28;
                sh.Merge(1, 0, 1, heads.Length - 1, title, XlsxWriter.TITLE);
                sh.Set(2, 0, info, XlsxWriter.PLAIN);
                for (int i = 0; i < heads.Length; i++) sh.Set(4, i, heads[i], XlsxWriter.LHDR);
                for (int r = 0; r < rows.Count; r++)
                {
                    int rowNo = 5 + r; sh.RowHeight[rowNo] = 22;
                    int k = rowColors[r].HasValue ? distinct.IndexOf(rowColors[r].Value.ToArgb()) : -1;
                    for (int c = 0; c < heads.Length; c++)
                    {
                        bool right = rightCols.Contains(c);
                        int st = k < 0 ? (right ? XlsxWriter.LCELL_R : XlsxWriter.LCELL) : (c == statusCol ? XlsxWriter.RowStyle(k, 2) : XlsxWriter.RowStyle(k, right ? 1 : 0));
                        sh.Set(rowNo, c, rows[r][c], st);
                    }
                }
                XlsxWriter.Save(path, new List<XSheet> { sh }, "#,##0.00", false);
            }
            finally { XlsxWriter.RowColors = new List<Tuple<string, string>>(); }
            return path;
        }

        /// <summary>Aynı listeyi (başlıklar + durum renkleri) A4 yatay PDF olarak masaüstüne kaydeder.</summary>
        public static string ListPdf(string title, string info, string[] heads, float[] weights, List<string[]> rows, List<Color?> rowColors, int statusCol, int[] rightCols)
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Teklif_Listesi_" + DateTime.Now.ToString("dd.MM.yyyy_HH.mm") + ".pdf");
            const int PW = 1754, PH = 1240, M = 50;
            float sum = weights.Sum(), tw = PW - 2 * M;
            var xs = new float[heads.Length + 1]; xs[0] = M;
            for (int i = 0; i < heads.Length; i++) xs[i + 1] = xs[i] + tw * weights[i] / sum;
            var fTitle = new Font("Segoe UI", 26f, FontStyle.Bold, GraphicsUnit.Pixel);
            var fInfo = new Font("Segoe UI", 15f, GraphicsUnit.Pixel);
            var fHead = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
            var fCell = new Font("Segoe UI", 15f, GraphicsUnit.Pixel);
            var fBold = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
            var pages = new List<Bitmap>();
            Graphics g = null; Bitmap bmp = null; float y = 0;
            Action newPage = () =>
            {
                if (g != null) g.Dispose();
                bmp = new Bitmap(PW, PH); bmp.SetResolution(150, 150); pages.Add(bmp);
                g = Graphics.FromImage(bmp); g.Clear(Color.White);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                y = M;
                if (pages.Count == 1)
                {
                    g.DrawString(title, fTitle, Brushes.Black, M, y); y += 42;
                    g.DrawString(info, fInfo, Brushes.DimGray, M, y); y += 34;
                }
                using (var b = new SolidBrush(Color.FromArgb(0x5A, 0x5A, 0x64))) g.FillRectangle(b, M, y, tw, 40);
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                    for (int i = 0; i < heads.Length; i++) g.DrawString(heads[i], fHead, Brushes.White, new RectangleF(xs[i] + 2, y, xs[i + 1] - xs[i] - 4, 40), sf);
                y += 40;
            };
            newPage();
            const float rh = 34;
            for (int r = 0; r < rows.Count; r++)
            {
                if (y + rh > PH - M - 30) newPage();
                Color? col = rowColors[r];
                if (col.HasValue) using (var b = new SolidBrush(Tint(col.Value, 0.22))) g.FillRectangle(b, M, y, tw, rh);
                for (int c = 0; c < heads.Length; c++)
                {
                    var rect = new RectangleF(xs[c] + 5, y, xs[c + 1] - xs[c] - 10, rh);
                    bool right = rightCols.Contains(c);
                    if (c == statusCol && col.HasValue && !string.IsNullOrEmpty(rows[r][c]))
                    {
                        using (var b = new SolidBrush(col.Value)) g.FillRectangle(b, xs[c], y, xs[c + 1] - xs[c], rh);
                        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                            g.DrawString(rows[r][c], fBold, Brushes.White, new RectangleF(xs[c], y, xs[c + 1] - xs[c], rh), sf);
                    }
                    else using (var sf = new StringFormat { Alignment = right ? StringAlignment.Far : StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                        g.DrawString(rows[r][c], fCell, Brushes.Black, rect, sf);
                }
                using (var p = new Pen(Color.FromArgb(200, 200, 205), 1f)) g.DrawLine(p, M, y + rh, M + tw, y + rh);
                y += rh;
            }
            if (g != null) g.Dispose();
            for (int i = 0; i < pages.Count; i++)
                using (var gg = Graphics.FromImage(pages[i]))
                {
                    gg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    gg.DrawString((i + 1) + " / " + pages.Count, fInfo, Brushes.Gray, new RectangleF(0, PH - 40, PW, 24), new StringFormat { Alignment = StringAlignment.Center });
                }
            PdfWriter.Save(path, pages, 841.89, 595.28);       // A4 yatay
            foreach (var p in pages) p.Dispose();
            return path;
        }
    }
}
