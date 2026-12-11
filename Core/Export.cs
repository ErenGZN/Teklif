using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using TeklifApp.UI;

namespace TeklifApp.Core
{
    // ====================================================================
    //  Harici paketsiz basit .xlsx yazıcı (stil + birleştirme + görsel)
    // ====================================================================
    /// <summary>Excel formülü (başında = yok) + önbellekteki sonuç değeri.</summary>
    public class XF
    {
        public string F; public double V;
        public XF(string f, double v) { F = f; V = v; }
    }

    public class XSheet
    {
        public string Name = "Sayfa";
        public Dictionary<int, Dictionary<int, KeyValuePair<object, int>>> Cells = new Dictionary<int, Dictionary<int, KeyValuePair<object, int>>>();
        public Dictionary<int, double> ColWidth = new Dictionary<int, double>();
        public Dictionary<int, double> RowHeight = new Dictionary<int, double>();
        public List<string> Merges = new List<string>();
        public List<Tuple<byte[], string, double, double, double, double>> Images = new List<Tuple<byte[], string, double, double, double, double>>(); // data, ext, xPx, yPx, wPx, hPx

        public void Set(int row, int col, object v, int style)
        {
            Dictionary<int, KeyValuePair<object, int>> r;
            if (!Cells.TryGetValue(row, out r)) { r = new Dictionary<int, KeyValuePair<object, int>>(); Cells[row] = r; }
            r[col] = new KeyValuePair<object, int>(v, style);
        }
        /// <summary>Birleştirilmiş alanın tüm hücrelerine stil verir (kenarlıklar için).</summary>
        public void Merge(int r1, int c1, int r2, int c2, object v, int style)
        {
            for (int r = r1; r <= r2; r++) for (int c = c1; c <= c2; c++) Set(r, c, r == r1 && c == c1 ? v : null, style);
            if (r1 != r2 || c1 != c2) Merges.Add(U.ColName(c1) + r1 + ":" + U.ColName(c2) + r2);
        }
    }

    public static class XlsxWriter
    {
        // Stil indeksleri
        public const int LHDR = 15, LCELL = 16, LCELL_R = 17;
        /// <summary>Liste dışa aktarımında durum renkleri: (açık ton, tam renk) ARGB hex. Save öncesinde doldurulur.</summary>
        public static List<Tuple<string, string>> RowColors = new List<Tuple<string, string>>();
        /// <summary>k. durum rengi için stil: 0 = açık tonlu satır (sola), 1 = açık tonlu satır (sağa), 2 = durum hücresi (dolu, beyaz yazı)</summary>
        public static int RowStyle(int k, int kind) { return 18 + 3 * k + kind; }
        public const int DEF = 0, HDR = 1, CELL_L = 2, CELL_C = 3, MONEY = 4, TITLE = 5, LABEL = 6, PCT = 7, BAND = 8, TOT = 9, NOTE = 10, IHDR = 11, PLAIN = 12, INT = 13, DATE = 14;

        static string Styles(string moneyFmt)
        {
            string f = "<font><sz val=\"{0}\"/><color rgb=\"{1}\"/><name val=\"Calibri\"/>{2}</font>";
            Func<double, string, bool, string> font = (sz, col, b) => string.Format(f, sz.ToString(U.INV), col, b ? "<b/>" : "");
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            sb.Append("<numFmts count=\"2\"><numFmt numFmtId=\"164\" formatCode=\"" + SecurityElement.Escape(moneyFmt) + "\"/><numFmt numFmtId=\"165\" formatCode=\"0.##\"/></numFmts>");
            sb.Append("<fonts count=\"9\">" + font(11, "FF000000", false) + font(7, "FF000000", true) + font(6.5, "FF000000", true) + font(8, "FF404040", true) +
                      font(20, "FF404040", true) + font(9, "FF404040", true) + font(8, "FFFFFFFF", true) + font(10, "FF000000", false) + font(10, "FFFFFFFF", true) + "</fonts>");
            sb.Append("<fills count=\"" + (5 + 2 * RowColors.Count) + "\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
                      "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFD9D9D9\"/></patternFill></fill>" +
                      "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFA6A6A6\"/></patternFill></fill>" +
                      "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF5A5A64\"/></patternFill></fill>" + ExtraFills() + "</fills>");
            sb.Append("<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border>" +
                      "<border><left style=\"thin\"><color rgb=\"FF000000\"/></left><right style=\"thin\"><color rgb=\"FF000000\"/></right><top style=\"thin\"><color rgb=\"FF000000\"/></top><bottom style=\"thin\"><color rgb=\"FF000000\"/></bottom><diagonal/></border></borders>");
            sb.Append("<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>");
            // font, fill, border, numFmt, h, v, wrap
            string[] xf = {
                X(0,0,0,0,"","",false),                      // 0 DEF
                X(2,2,1,0,"center","center",true),           // 1 HDR
                X(1,0,1,0,"left","center",true),             // 2 CELL_L
                X(1,0,1,0,"center","center",true),           // 3 CELL_C
                X(1,0,1,164,"center","center",false),        // 4 MONEY
                X(4,0,1,0,"center","center",true),           // 5 TITLE
                X(3,0,1,0,"left","center",true),             // 6 LABEL
                X(1,0,1,10,"center","center",false),         // 7 PCT
                X(0,3,1,0,"","",false),                      // 8 BAND
                X(5,0,1,0,"center","center",true),           // 9 TOT
                X(5,0,1,0,"left","top",true),                // 10 NOTE
                X(6,4,1,0,"center","center",true),           // 11 IHDR
                X(1,0,0,0,"left","center",false),            // 12 PLAIN
                X(1,0,1,165,"center","center",false),        // 13 INT
                X(3,0,1,14,"center","center",false) };       // 14 DATE
            var all = new List<string>(xf);
            all.Add(X(8, 4, 1, 0, "center", "center", true));      // 15 LHDR
            all.Add(X(7, 0, 1, 0, "left", "center", true));        // 16 LCELL
            all.Add(X(7, 0, 1, 0, "right", "center", false));      // 17 LCELL_R
            for (int k = 0; k < RowColors.Count; k++)
            {
                all.Add(X(7, 5 + 2 * k, 1, 0, "left", "center", true));
                all.Add(X(7, 5 + 2 * k, 1, 0, "right", "center", false));
                all.Add(X(8, 6 + 2 * k, 1, 0, "center", "center", true));
            }
            sb.Append("<cellXfs count=\"" + all.Count + "\">" + string.Concat(all) + "</cellXfs>");
            sb.Append("</styleSheet>");
            return sb.ToString();
        }

        static string ExtraFills()
        {
            var sb = new StringBuilder();
            foreach (var c in RowColors)
                sb.Append("<fill><patternFill patternType=\"solid\"><fgColor rgb=\"" + c.Item1 + "\"/></patternFill></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"" + c.Item2 + "\"/></patternFill></fill>");
            return sb.ToString();
        }

        static bool nb;   // true: hücre kenarlıkları yazılmaz ("Çizgileri kaldır")

        static string X(int font, int fill, int border, int nf, string h, string v, bool wrap)
        {
            if (nb) border = 0;
            string al = (h == "" && v == "" && !wrap) ? "" :
                "<alignment" + (h != "" ? " horizontal=\"" + h + "\"" : "") + (v != "" ? " vertical=\"" + v + "\"" : "") + (wrap ? " wrapText=\"1\"" : "") + "/>";
            return "<xf numFmtId=\"" + nf + "\" fontId=\"" + font + "\" fillId=\"" + fill + "\" borderId=\"" + border + "\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\">" + al + "</xf>";
        }

        public static void Save(string path, List<XSheet> sheets, string moneyFmt, bool noBorders = false)
        {
            nb = noBorders;
            if (File.Exists(path)) File.Delete(path);
            using (var fs = File.Create(path))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                Action<string, string> add = (name, content) =>
                {
                    var e = zip.CreateEntry(name);
                    using (var s = new StreamWriter(e.Open(), new UTF8Encoding(false))) s.Write(content);
                };
                var ct = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                    "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                    "<Default Extension=\"png\" ContentType=\"image/png\"/><Default Extension=\"jpeg\" ContentType=\"image/jpeg\"/>" +
                    "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                    "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
                var wb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
                var wbRels = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
                int imgNo = 0;
                for (int i = 0; i < sheets.Count; i++)
                {
                    var sh = sheets[i]; int n = i + 1;
                    ct.Append("<Override PartName=\"/xl/worksheets/sheet" + n + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
                    wb.Append("<sheet name=\"" + SecurityElement.Escape(sh.Name) + "\" sheetId=\"" + n + "\" r:id=\"rId" + n + "\"/>");
                    wbRels.Append("<Relationship Id=\"rId" + n + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet" + n + ".xml\"/>");
                    bool hasImg = sh.Images.Count > 0;
                    add("xl/worksheets/sheet" + n + ".xml", SheetXml(sh, hasImg));
                    if (hasImg)
                    {
                        ct.Append("<Override PartName=\"/xl/drawings/drawing" + n + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.drawing+xml\"/>");
                        add("xl/worksheets/_rels/sheet" + n + ".xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing\" Target=\"../drawings/drawing" + n + ".xml\"/></Relationships>");
                        var dr = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><xdr:wsDr xmlns:xdr=\"http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");
                        var drRels = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
                        int k = 0;
                        foreach (var im in sh.Images)
                        {
                            k++; imgNo++;
                            string media = "image" + imgNo + "." + im.Item2;
                            var me = zip.CreateEntry("xl/media/" + media);
                            using (var s = me.Open()) s.Write(im.Item1, 0, im.Item1.Length);
                            drRels.Append("<Relationship Id=\"rId" + k + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"../media/" + media + "\"/>");
                            long x = (long)(im.Item3 * 9525), y = (long)(im.Item4 * 9525), w = (long)(im.Item5 * 9525), h = (long)(im.Item6 * 9525);
                            dr.Append("<xdr:absoluteAnchor><xdr:pos x=\"" + x + "\" y=\"" + y + "\"/><xdr:ext cx=\"" + w + "\" cy=\"" + h + "\"/>" +
                                "<xdr:pic><xdr:nvPicPr><xdr:cNvPr id=\"" + (k + 1) + "\" name=\"Resim " + k + "\"/><xdr:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></xdr:cNvPicPr></xdr:nvPicPr>" +
                                "<xdr:blipFill><a:blip r:embed=\"rId" + k + "\"/><a:stretch><a:fillRect/></a:stretch></xdr:blipFill>" +
                                "<xdr:spPr><a:xfrm><a:off x=\"" + x + "\" y=\"" + y + "\"/><a:ext cx=\"" + w + "\" cy=\"" + h + "\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></xdr:spPr></xdr:pic><xdr:clientData/></xdr:absoluteAnchor>");
                        }
                        dr.Append("</xdr:wsDr>"); drRels.Append("</Relationships>");
                        add("xl/drawings/drawing" + n + ".xml", dr.ToString());
                        add("xl/drawings/_rels/drawing" + n + ".xml.rels", drRels.ToString());
                    }
                }
                wb.Append("</sheets><calcPr calcId=\"191029\" fullCalcOnLoad=\"1\"/></workbook>");
                wbRels.Append("<Relationship Id=\"rId" + (sheets.Count + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
                ct.Append("</Types>");
                add("[Content_Types].xml", ct.ToString());
                add("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                add("xl/workbook.xml", wb.ToString());
                add("xl/_rels/workbook.xml.rels", wbRels.ToString());
                add("xl/styles.xml", Styles(moneyFmt));
            }
        }

        static string SheetXml(XSheet sh, bool drawing)
        {
            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");
            sb.Append("<sheetViews><sheetView showGridLines=\"0\" workbookViewId=\"0\"/></sheetViews><sheetFormatPr defaultRowHeight=\"15\"/>");
            if (sh.ColWidth.Count > 0)
            {
                sb.Append("<cols>");
                foreach (var c in sh.ColWidth.OrderBy(x => x.Key))
                    sb.Append("<col min=\"" + (c.Key + 1) + "\" max=\"" + (c.Key + 1) + "\" width=\"" + c.Value.ToString(U.INV) + "\" customWidth=\"1\"/>");
                sb.Append("</cols>");
            }
            sb.Append("<sheetData>");
            var rows = sh.Cells.Keys.Union(sh.RowHeight.Keys).OrderBy(x => x);
            foreach (int r in rows)
            {
                sb.Append("<row r=\"" + r + "\"");
                double ht; if (sh.RowHeight.TryGetValue(r, out ht)) sb.Append(" ht=\"" + ht.ToString(U.INV) + "\" customHeight=\"1\"");
                sb.Append(">");
                Dictionary<int, KeyValuePair<object, int>> cells;
                if (sh.Cells.TryGetValue(r, out cells))
                    foreach (var c in cells.OrderBy(x => x.Key))
                    {
                        string rf = U.ColName(c.Key) + r; object v = c.Value.Key; int st = c.Value.Value;
                        if (v == null) sb.Append("<c r=\"" + rf + "\" s=\"" + st + "\"/>");
                        else if (v is XF)
                            sb.Append("<c r=\"" + rf + "\" s=\"" + st + "\"><f>" + SecurityElement.Escape(((XF)v).F) + "</f><v>" + ((XF)v).V.ToString("R", U.INV) + "</v></c>");
                        else if (v is double || v is int || v is float)
                            sb.Append("<c r=\"" + rf + "\" s=\"" + st + "\"><v>" + Convert.ToDouble(v).ToString("R", U.INV) + "</v></c>");
                        else if (v is DateTime)
                            sb.Append("<c r=\"" + rf + "\" s=\"" + st + "\"><v>" + ((DateTime)v).ToOADate().ToString(U.INV) + "</v></c>");
                        else
                            sb.Append("<c r=\"" + rf + "\" s=\"" + st + "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" + SecurityElement.Escape(Clean(v.ToString())) + "</t></is></c>");
                    }
                sb.Append("</row>");
            }
            sb.Append("</sheetData>");
            if (sh.Merges.Count > 0)
            {
                sb.Append("<mergeCells count=\"" + sh.Merges.Count + "\">");
                foreach (var m in sh.Merges) sb.Append("<mergeCell ref=\"" + m + "\"/>");
                sb.Append("</mergeCells>");
            }
            sb.Append("<pageMargins left=\"0.2\" right=\"0.2\" top=\"0.2\" bottom=\"0.2\" header=\"0\" footer=\"0\"/><pageSetup paperSize=\"9\" orientation=\"portrait\" fitToHeight=\"0\"/>");
            if (drawing) sb.Append("<drawing r:id=\"rId1\"/>");
            sb.Append("</worksheet>");
            return sb.ToString();
        }

        static string Clean(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s) if (c >= 32 || c == '\n' || c == '\t' || c == '\r') sb.Append(c);
            return sb.ToString();
        }
    }

    // ====================================================================
    //  Teklifi dışa aktarma: PDF, Excel (Teklif + Teklif 2 sekmesi), ürün görselleri klasörü
    // ====================================================================
    public static partial class OfferExport
    {
        static string Desktop => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        public static string SafeName(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) s = "Teklif";
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '-');
            return s.Trim();
        }

        public static string Pdf(SheetModel m)
        {
            string path = Path.Combine(Desktop, SafeName(m.ProjeAdi) + "_" + DateTime.Now.ToString("dd.MM.yyyy_HH.mm") + ".pdf");
            PdfTo(m, path);
            return path;
        }

        /// <summary>Teklifi verilen yola PDF olarak yazar (e-posta eki için de kullanılır).</summary>
        public static void PdfTo(SheetModel m, string path)
        {
            var pages = SheetRenderer.RenderPdfPages(m);
            PdfWriter.Save(path, pages);
            foreach (var p in pages) p.Dispose();
        }

        /// <summary>Satırın görseli: ürün için önbellekten, özel ürün için seçilen dosyadan.</summary>
        static byte[] LineImg(SheetLine l, out string ext)
        {
            if (!string.IsNullOrEmpty(l.CustomId)) return ReadFile(l.ImagePath, out ext);
            return ReadImage(l.Kod, out ext);
        }

        static byte[] ReadImage(string kod, out string ext)
        {
            ext = "jpeg";
            try
            {
                string p = Path.Combine(Paths.Images, new string(kod.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray()) + ".img");
                if (!File.Exists(p)) return null;
                var d = File.ReadAllBytes(p);
                if (d.Length > 4 && d[0] == 0x89 && d[1] == 0x50) ext = "png";
                return d;
            }
            catch { return null; }
        }

        /// <summary>Teklifte gizlenen görseller Excel çıktısında da yer almaz.</summary>
        static bool Vis(string id) { return App.Settings.Adj(id).Visible; }

        static byte[] ReadFile(string path, out string ext)
        {
            ext = "png";
            try
            {
                string p = Paths.Res(path);
                if (!File.Exists(p)) return null;
                var d = File.ReadAllBytes(p);
                ext = (d.Length > 2 && d[0] == 0xFF && d[1] == 0xD8) ? "jpeg" : "png";
                if (!(d.Length > 4 && ((d[0] == 0x89 && d[1] == 0x50) || (d[0] == 0xFF && d[1] == 0xD8)))) return null;   // gif/bmp vb. dahil edilmez
                return d;
            }
            catch { return null; }
        }

        static void AddImage(XSheet sh, byte[] data, string ext, double x, double y, double boxW, double boxH)
        {
            if (data == null) return;
            try
            {
                using (var ms = new MemoryStream(data)) using (var im = Image.FromStream(ms))
                {
                    double sc = Math.Min(boxW / im.Width, boxH / im.Height);
                    double w = im.Width * sc, h = im.Height * sc;
                    sh.Images.Add(Tuple.Create(data, ext, x + (boxW - w) / 2, y + (boxH - h) / 2, w, h));
                }
            }
            catch { }
        }

        public static string Excel(SheetModel m)
        {
            if (m.Form == "Online") return ExcelOnline(m);
            if (m.Form == "SSH") return ExcelSsh(m);
            string path = Path.Combine(Desktop, SafeName(m.ProjeAdi) + "_" + DateTime.Now.ToString("dd.MM.yyyy_HH.mm") + ".xlsx");
            var s = App.Settings;
            int nc = m.Categories.Count, n = m.Lines.Count;
            int firstRow = 12, lastRow = Math.Max(12, 11 + n);
            // Teklif 2 sayfasındaki kabul tablosu: A=Kategori, B=Faaliyet, C=Nakliye, D=Montaj, E=Toplam oran
            int rateHdr = nc + 5, rateFirst = nc + 6, rateLast = nc + 5 + Math.Max(1, nc);
            string rateRange = "'Teklif 2'!$A$" + rateFirst + ":$E$" + rateLast;
            Func<string, double> rateOf = key => { var c = m.Categories.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase)); return c == null ? 0 : c.Total; };

            // ---------------- Sayfa 1: Teklif ----------------
            var sh = new XSheet { Name = "Teklif" };
            double[] w = { 3.5, 2.66, 20.5, 11, 27.5, 6.83, 13.5, 13.5, 13.5, 13.5, 14.66, 1.66, 11, 14, 14, 14, 15, 9, 1.66, 13, 13, 14 };
            for (int i = 0; i < w.Length; i++) sh.ColWidth[i] = w[i];
            double[] px = new double[w.Length + 1];
            for (int i = 0; i < w.Length; i++) px[i + 1] = px[i] + Math.Truncate(w[i] * 7 + 5);
            double rowY = 0; var ry = new Dictionary<int, double>();
            Action<int, double> setH = (r, pt) => { sh.RowHeight[r] = pt; ry[r] = rowY; rowY += pt * 96 / 72; };

            setH(1, 52.5);
            sh.Merge(1, 1, 1, 2, null, XlsxWriter.CELL_C); sh.Merge(1, 3, 1, 8, m.CompanyText, XlsxWriter.LABEL); sh.Merge(1, 9, 1, 10, null, XlsxWriter.CELL_C);
            string e1 = null, e2 = null; var lg1 = Vis("logoL") ? ReadFile(s.LeftLogo, out e1) : null; var lg2 = Vis("logoR") ? ReadFile(s.RightLogo, out e2) : null; e1 = e1 ?? "png"; e2 = e2 ?? "png";
            AddImage(sh, lg1, e1, px[1] + 4, 4, px[3] - px[1] - 8, 52.5 * 96 / 72 - 8);
            AddImage(sh, lg2, e2, px[9] + 4, 4, px[11] - px[9] - 8, 52.5 * 96 / 72 - 8);
            setH(2, 41.25);
            sh.Merge(2, 1, 2, 8, m.L("title"), XlsxWriter.TITLE); sh.Set(2, 9, m.L("date"), XlsxWriter.LABEL); sh.Set(2, 10, m.Date, XlsxWriter.DATE);
            string[] lk = { "projectName", "projectNo", "customer", "authorized", "tel", "email" };
            string[] lv = { m.ProjeAdi, m.ProjeNo, m.Musteri, m.Yetkili, m.MusteriTel, m.MusteriEposta };
            for (int i = 0; i < 6; i++)
            {
                int r = 3 + i; setH(r, 24.75);
                sh.Merge(r, 1, r, 2, m.L(lk[i]), XlsxWriter.LABEL); sh.Merge(r, 3, r, 5, lv[i], XlsxWriter.CELL_C);
            }
            string[] rl = { m.L("salesManager"), m.L("tel"), m.L("email") }; string[] rv = { m.SatisYoneticisi, m.SatisTel, m.SatisEposta };
            for (int i = 0; i < 3; i++) { sh.Merge(3 + i * 2, 6, 4 + i * 2, 8, rl[i], XlsxWriter.LABEL); sh.Merge(3 + i * 2, 9, 4 + i * 2, 10, rv[i], XlsxWriter.LABEL); }
            setH(9, 0.75);
            setH(10, 33.75);
            string[] hk = { "colNo", "colImage", "colCode", "colDesc", "colQty", "colMaterial", "colGroup", "colList", "colDisc", "colTotal" };
            for (int i = 0; i < 10; i++) sh.Set(10, 1 + i, m.L(hk[i]), XlsxWriter.HDR);
            string[] ih = { "İSKONTO ORANI", "ÜRÜN KODU", "MALZEME", "İŞÇİLİK", "NİHAİ MALİYET", "KAR" };
            for (int i = 0; i < 6; i++) sh.Set(10, 12 + i, ih[i], XlsxWriter.IHDR);
            // formüllerin girdisi olan yardımcı sütunlar (T, U, V)
            sh.Set(10, 19, "BİRİM MALZEME", XlsxWriter.IHDR); sh.Set(10, 20, "BİRİM İŞÇİLİK", XlsxWriter.IHDR); sh.Set(10, 21, "KATEGORİ", XlsxWriter.IHDR);
            setH(11, 3);
            for (int c = 1; c <= 10; c++) sh.Set(11, c, null, XlsxWriter.BAND);

            int row = firstRow;
            for (int i = 0; i < n; i++, row++)
            {
                var l = m.Lines[i];
                setH(row, 60);
                sh.Set(row, 1, i + 1, XlsxWriter.INT); sh.Set(row, 2, null, XlsxWriter.CELL_C);
                sh.Set(row, 3, l.Disp, XlsxWriter.CELL_L);
                sh.Set(row, 4, l.Tanim + (string.IsNullOrEmpty(l.Aciklama) ? "" : " ------- " + l.Aciklama), XlsxWriter.CELL_L);
                sh.Set(row, 5, l.Qty, XlsxWriter.INT); sh.Set(row, 6, l.Material, XlsxWriter.CELL_C); sh.Set(row, 7, l.ProductGroup, XlsxWriter.CELL_C);
                // I: liste fiyatı (girdi)  |  J: iskontolu = liste x (1 - iskonto)  |  K: toplam = miktar x iskontolu
                sh.Set(row, 8, l.List, XlsxWriter.MONEY);
                sh.Set(row, 9, new XF("I" + row + "*(1-M" + row + ")", l.Unit), XlsxWriter.MONEY);
                sh.Set(row, 10, new XF("F" + row + "*J" + row, l.Total), XlsxWriter.MONEY);
                // M: iskonto oranı (girdi) | N: kod | O: malzeme = birim malzeme x miktar | P: işçilik | Q: nihai maliyet | R: kar
                double um = l.Qty > 0 ? l.Mat / l.Qty : 0, ui = l.Qty > 0 ? l.Isc / l.Qty : 0;
                sh.Set(row, 12, l.Discount, XlsxWriter.PCT); sh.Set(row, 13, l.Kod, XlsxWriter.CELL_C);
                sh.Set(row, 14, new XF("T" + row + "*F" + row, l.Mat), XlsxWriter.MONEY);
                sh.Set(row, 15, new XF("U" + row + "*F" + row, l.Isc), XlsxWriter.MONEY);
                sh.Set(row, 16, new XF("(O" + row + "+P" + row + ")*(1+IFERROR(VLOOKUP(V" + row + "," + rateRange + ",5,FALSE),0))", l.Nihai), XlsxWriter.MONEY);
                sh.Set(row, 17, new XF("IF(Q" + row + "=0,0,K" + row + "/Q" + row + "-1)", l.Kar), XlsxWriter.PCT);
                sh.Set(row, 19, um, XlsxWriter.MONEY); sh.Set(row, 20, ui, XlsxWriter.MONEY); sh.Set(row, 21, l.Kategori, XlsxWriter.CELL_C);
                string ext; var d = LineImg(l, out ext);
                AddImage(sh, d, ext, px[2] + 20, ry[row] + 4, px[3] - px[2] - 40, 60 * 96 / 72 - 8);
            }
            // toplamlar
            string[] tl = { m.L("sumTotal"), "%" + (m.KdvRate * 100).ToString("0.##", U.TR) + " " + m.L("vat"), m.L("grand") };
            int tr0 = row;
            string kdv = m.KdvRate.ToString("R", U.INV);
            object[] tv = {
                new XF("SUM(K" + firstRow + ":K" + lastRow + ")", m.Toplam),
                new XF("K" + tr0 + "*" + kdv, m.Kdv),
                new XF("K" + tr0 + "+K" + (tr0 + 1), m.Genel) };
            for (int i = 0; i < 3; i++)
            {
                int r = tr0 + i; setH(r, 20.25);
                if (i == 0) sh.Merge(r, 1, r + 2, 7, null, XlsxWriter.CELL_C);
                sh.Merge(r, 8, r, 9, tl[i], XlsxWriter.TOT); sh.Set(r, 10, tv[i], XlsxWriter.MONEY);
            }
            sh.Merge(tr0, 12, tr0, 13, "TOPLAM", XlsxWriter.TOT);
            sh.Set(tr0, 14, new XF("SUM(O" + firstRow + ":O" + lastRow + ")", m.Mat), XlsxWriter.MONEY);
            sh.Set(tr0, 15, new XF("SUM(P" + firstRow + ":P" + lastRow + ")", m.Isc), XlsxWriter.MONEY);
            sh.Set(tr0, 16, new XF("SUM(Q" + firstRow + ":Q" + lastRow + ")", m.Nihai), XlsxWriter.MONEY);
            sh.Set(tr0, 17, new XF("IF(Q" + tr0 + "=0,0,K" + tr0 + "/Q" + tr0 + "-1)", m.Kar), XlsxWriter.PCT);
            string we = null; var wide = Vis("wide") ? ReadFile(s.WideLogo, out we) : null; we = we ?? "png";
            AddImage(sh, wide, we, px[1] + 10, ry[tr0] + 4, px[10] - px[1] - 20, 20.25 * 3 * 96 / 72 - 8);
            int nr = tr0 + 3;
            setH(nr, 30.75); sh.Merge(nr, 1, nr, 10, m.L("note"), XlsxWriter.LABEL);
            string noteAll = m.Note ?? ""; foreach (var ex in m.ExtraTexts) noteAll += "\n\n" + ex;
            setH(nr + 1, Math.Max(81, 12 * (noteAll.Split('\n').Length + 1))); sh.Merge(nr + 1, 1, nr + 1, 10, noteAll, XlsxWriter.NOTE);
            setH(nr + 2, 3); for (int c = 1; c <= 10; c++) sh.Set(nr + 2, c, null, XlsxWriter.BAND);
            int fr = nr + 3; setH(fr, 45); sh.Merge(fr, 1, fr, 10, null, XlsxWriter.CELL_C);
            var fimgs = s.FooterImages.Where(p => Vis("foot:" + p)).Select(p => { string x; var dd = ReadFile(p, out x); return Tuple.Create(dd, x); }).Where(t => t.Item1 != null).ToList();
            if (fimgs.Count > 0)
            {
                double slot = (px[11] - px[1] - 20) / fimgs.Count, hh = 45 * 96 / 72 - 8;
                for (int i = 0; i < fimgs.Count; i++) AddImage(sh, fimgs[i].Item1, fimgs[i].Item2, px[1] + 10 + i * slot, ry[fr] + 4, slot - 8, hh);
            }

            // ---------------- Sayfa 2: Teklif 2 (kategori özeti + kabuller) ----------------
            var s2 = new XSheet { Name = "Teklif 2" };
            double[] w2 = { 22, 14, 20, 20, 20, 22, 14 };
            for (int i = 0; i < w2.Length; i++) s2.ColWidth[i] = w2[i];
            string[] h2 = { "Kategori", "Toplam Adet", "Toplam Teklif Tutarı", "Toplam Maliyet", "Toplam İşçilik", "Toplam Nihai Maliyet", "Toplam Kar" };
            s2.RowHeight[1] = 30;
            for (int i = 0; i < 7; i++) s2.Set(1, i, h2[i], XlsxWriter.HDR);
            string rg = "$" + firstRow + ":$"; // yardımcı
            Func<string, string> col = c => "Teklif!$" + c + "$" + firstRow + ":$" + c + "$" + lastRow;
            int r2 = 2; double tq = 0, tt = 0, tm = 0, ti = 0, tn = 0;
            foreach (var c in m.Categories)
            {
                var ls = m.Lines.Where(x => string.Equals(x.Kategori, c.Key, StringComparison.OrdinalIgnoreCase)).ToList();
                double q = ls.Sum(x => x.Qty), t = ls.Sum(x => x.Total), mm = ls.Sum(x => x.Mat), ii = ls.Sum(x => x.Isc), nn = (mm + ii) * (1 + c.Total);
                s2.Set(r2, 0, c.Key, XlsxWriter.CELL_L);
                s2.Set(r2, 1, new XF("SUMIF(" + col("V") + ",$A" + r2 + "," + col("F") + ")", q), XlsxWriter.INT);
                s2.Set(r2, 2, new XF("SUMIF(" + col("V") + ",$A" + r2 + "," + col("K") + ")", t), XlsxWriter.MONEY);
                s2.Set(r2, 3, new XF("SUMIF(" + col("V") + ",$A" + r2 + "," + col("O") + ")", mm), XlsxWriter.MONEY);
                s2.Set(r2, 4, new XF("SUMIF(" + col("V") + ",$A" + r2 + "," + col("P") + ")", ii), XlsxWriter.MONEY);
                s2.Set(r2, 5, new XF("(D" + r2 + "+E" + r2 + ")*(1+IFERROR(VLOOKUP($A" + r2 + ",$A$" + rateFirst + ":$E$" + rateLast + ",5,FALSE),0))", nn), XlsxWriter.MONEY);
                s2.Set(r2, 6, new XF("IF(F" + r2 + "=0,0,C" + r2 + "/F" + r2 + "-1)", nn == 0 ? 0 : t / nn - 1), XlsxWriter.PCT);
                tq += q; tt += t; tm += mm; ti += ii; tn += nn; r2++;
            }
            int c1 = 2, c2 = r2 - 1;
            s2.Set(r2, 0, "TOPLAM", XlsxWriter.TOT);
            s2.Set(r2, 1, new XF("SUM(B" + c1 + ":B" + c2 + ")", tq), XlsxWriter.INT);
            s2.Set(r2, 2, new XF("SUM(C" + c1 + ":C" + c2 + ")", tt), XlsxWriter.MONEY);
            s2.Set(r2, 3, new XF("SUM(D" + c1 + ":D" + c2 + ")", tm), XlsxWriter.MONEY);
            s2.Set(r2, 4, new XF("SUM(E" + c1 + ":E" + c2 + ")", ti), XlsxWriter.MONEY);
            s2.Set(r2, 5, new XF("SUM(F" + c1 + ":F" + c2 + ")", tn), XlsxWriter.MONEY);
            s2.Set(r2, 6, new XF("IF(F" + r2 + "=0,0,C" + r2 + "/F" + r2 + "-1)", tn == 0 ? 0 : tt / tn - 1), XlsxWriter.PCT);

            // kabuller tablosu: burayı değiştirince Teklif sayfasındaki nihai maliyet/kar formülleri otomatik güncellenir
            s2.Set(rateHdr - 1, 0, "KABULLER — oranları değiştirince Teklif sayfası otomatik hesaplanır", XlsxWriter.PLAIN);
            string[] rh = { "Kategori", "Faaliyet", "Nakliye", "Montaj", "Toplam Oran", "Gösterilen Ad" };
            for (int i = 0; i < rh.Length; i++) s2.Set(rateHdr, i, rh[i], XlsxWriter.HDR);
            int rr = rateFirst;
            foreach (var c in m.Categories)
            {
                s2.Set(rr, 0, c.Key, XlsxWriter.CELL_L);
                s2.Set(rr, 1, c.Faaliyet, XlsxWriter.PCT); s2.Set(rr, 2, c.Nakliye, XlsxWriter.PCT); s2.Set(rr, 3, c.Montaj, XlsxWriter.PCT);
                s2.Set(rr, 4, new XF("B" + rr + "+C" + rr + "+D" + rr, c.Total), XlsxWriter.PCT);
                s2.Set(rr, 5, c.Name, XlsxWriter.CELL_L);
                rr++;
            }

            string sym = m.Cur == "TL" ? "₺" : m.Cur == "USD" ? "$" : "€";
            XlsxWriter.Save(path, new List<XSheet> { sh, s2 }, "\"" + sym + "\"#,##0.00", m.NoBorders);
            return path;
        }

        /// <summary>Tekliftekileri ürün görsellerini masaüstünde "ProjeAdı_Görseller" klasörüne kaydeder.</summary>
        public static string Images(SheetModel m)
        {
            string dir = Path.Combine(Desktop, SafeName(m.ProjeAdi) + "_Gorseller");
            Directory.CreateDirectory(dir);
            int n = 0;
            foreach (var l in m.Lines)
            {
                string ext; var d = LineImg(l, out ext);
                if (d == null) continue;
                File.WriteAllBytes(Path.Combine(dir, SafeName(l.Disp) + (ext == "png" ? ".png" : ".jpg")), d);
                n++;
            }
            return dir + "|" + n;
        }
    }
}
