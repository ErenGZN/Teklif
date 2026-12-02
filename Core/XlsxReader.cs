using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace TeklifApp.Core
{
    /// <summary>
    /// .xlsx dosyalarını harici kütüphane olmadan, akış (streaming) olarak okur.
    /// Büyük dosyalarda (70.000+ satır) hızlıdır.
    /// </summary>
    public static class XlsxReader
    {
        const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        /// <summary>
        /// Sayfayı okur. Dönen listenin i. elemanı (firstRow + i). satırdır. Her satır maxCol+1 uzunluktadır.
        /// </summary>
        public static List<string[]> Read(string file, string sheetName, int firstRow, int maxCol)
        {
            using (var zip = ZipFile.OpenRead(file))
            {
                var shared = LoadShared(zip);
                string path = ResolveSheet(zip, sheetName);
                var entry = zip.GetEntry(path);
                if (entry == null) throw new Exception("Sayfa dosyası bulunamadı: " + path);

                var rows = new List<string[]>();
                using (var st = entry.Open())
                using (var xr = XmlReader.Create(st, new XmlReaderSettings { IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Prohibit }))
                {
                    int curRow = 0, curCol = -1;
                    string curType = null;
                    bool read = true;
                    while (true)
                    {
                        if (read) { if (!xr.Read()) break; }
                        read = true;
                        if (xr.NodeType != XmlNodeType.Element) continue;

                        string ln = xr.LocalName;
                        if (ln == "row")
                        {
                            string r = xr.GetAttribute("r");
                            if (r != null) curRow = int.Parse(r);
                            else curRow++;
                            if (curRow >= firstRow)
                            {
                                int need = curRow - firstRow + 1;
                                while (rows.Count < need) rows.Add(NewRow(maxCol));
                            }
                        }
                        else if (ln == "c")
                        {
                            string r = xr.GetAttribute("r");
                            curType = xr.GetAttribute("t");
                            curCol = r == null ? curCol + 1 : ColFromRef(r);
                        }
                        else if (ln == "v")
                        {
                            string v = xr.ReadElementContentAsString();
                            read = false;
                            Put(rows, curRow, firstRow, curCol, maxCol, Convert(v, curType, shared));
                        }
                        else if (ln == "is")
                        {
                            var sb = new StringBuilder();
                            using (var sub = xr.ReadSubtree())
                            {
                                bool rd = true;
                                while (true)
                                {
                                    if (rd) { if (!sub.Read()) break; }
                                    rd = true;
                                    if (sub.NodeType == XmlNodeType.Element)
                                    {
                                        if (sub.LocalName == "rPh") { sub.Skip(); rd = false; }
                                        else if (sub.LocalName == "t") { sb.Append(sub.ReadElementContentAsString()); rd = false; }
                                    }
                                }
                            }
                            Put(rows, curRow, firstRow, curCol, maxCol, sb.ToString());
                        }
                    }
                }
                return rows;
            }
        }

        /// <summary>Çalışma kitabındaki sayfa adlarını döndürür.</summary>
        public static List<string> SheetNames(string file)
        {
            var list = new List<string>();
            using (var zip = ZipFile.OpenRead(file))
            {
                var e = zip.GetEntry("xl/workbook.xml");
                using (var xr = XmlReader.Create(e.Open()))
                    while (xr.Read())
                        if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "sheet")
                            list.Add(xr.GetAttribute("name"));
            }
            return list;
        }

        static string[] NewRow(int maxCol)
        {
            var a = new string[maxCol + 1];
            for (int i = 0; i < a.Length; i++) a[i] = "";
            return a;
        }

        static void Put(List<string[]> rows, int curRow, int firstRow, int col, int maxCol, string val)
        {
            if (curRow < firstRow || col < 0 || col > maxCol) return;
            int idx = curRow - firstRow;
            if (idx < rows.Count) rows[idx][col] = val ?? "";
        }

        static string Convert(string v, string type, List<string> shared)
        {
            if (type == "s")
            {
                int i;
                if (int.TryParse(v, out i) && i >= 0 && i < shared.Count) return shared[i];
                return "";
            }
            if (type == "b") return v == "1" ? "TRUE" : "FALSE";
            return v ?? "";
        }

        static int ColFromRef(string cellRef)
        {
            int n = 0;
            foreach (char ch in cellRef)
            {
                if (ch >= 'A' && ch <= 'Z') n = n * 26 + (ch - 'A' + 1);
                else if (ch >= 'a' && ch <= 'z') n = n * 26 + (ch - 'a' + 1);
                else break;
            }
            return n - 1;
        }

        static List<string> LoadShared(ZipArchive zip)
        {
            var list = new List<string>();
            var e = zip.GetEntry("xl/sharedStrings.xml");
            if (e == null) return list;
            using (var st = e.Open())
            using (var xr = XmlReader.Create(st, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
            {
                while (xr.Read())
                {
                    if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "si")
                    {
                        var sb = new StringBuilder();
                        using (var sub = xr.ReadSubtree())
                        {
                            bool rd = true;
                            while (true)
                            {
                                if (rd) { if (!sub.Read()) break; }
                                rd = true;
                                if (sub.NodeType == XmlNodeType.Element)
                                {
                                    if (sub.LocalName == "rPh") { sub.Skip(); rd = false; }
                                    else if (sub.LocalName == "t") { sb.Append(sub.ReadElementContentAsString()); rd = false; }
                                }
                            }
                        }
                        list.Add(sb.ToString());
                    }
                }
            }
            return list;
        }

        static string ResolveSheet(ZipArchive zip, string sheetName)
        {
            var sheets = new List<KeyValuePair<string, string>>(); // name, rId
            using (var xr = XmlReader.Create(zip.GetEntry("xl/workbook.xml").Open()))
                while (xr.Read())
                    if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "sheet")
                        sheets.Add(new KeyValuePair<string, string>(xr.GetAttribute("name"), xr.GetAttribute("id", RelNs)));

            if (sheets.Count == 0) throw new Exception("Excel dosyasında sayfa bulunamadı.");

            string rid = null;
            if (string.IsNullOrWhiteSpace(sheetName)) rid = sheets[0].Value;
            else
            {
                foreach (var s in sheets)
                    if (string.Equals(s.Key.Trim(), sheetName.Trim(), StringComparison.OrdinalIgnoreCase)) { rid = s.Value; break; }
                if (rid == null)
                {
                    var names = new List<string>();
                    foreach (var s in sheets) names.Add(s.Key);
                    throw new Exception("'" + sheetName + "' sayfası bulunamadı. Dosyadaki sayfalar: " + string.Join(", ", names));
                }
            }

            string target = null;
            using (var xr = XmlReader.Create(zip.GetEntry("xl/_rels/workbook.xml.rels").Open()))
                while (xr.Read())
                    if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "Relationship" && xr.GetAttribute("Id") == rid)
                        target = xr.GetAttribute("Target");
            if (target == null) throw new Exception("Sayfa ilişkisi çözülemedi.");
            target = target.Replace('\\', '/');
            return target.StartsWith("/") ? target.TrimStart('/') : "xl/" + target;
        }
    }
}
