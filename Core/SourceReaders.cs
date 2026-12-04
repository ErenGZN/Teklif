using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Xml.XPath;

namespace TeklifApp.Core
{
    /// <summary>
    /// Excel dışındaki veri kaynakları: XML, JSON ve CSV. Her kaynak alanı için esnek bir yol tanımlanır:
    ///   XML  → kayda göre göreli XPath  (Code, @id, Prices/Price[@type='list'], Currency[@CurrencyCode='USD']/ForexSelling ...)
    ///   JSON → nokta yolu               (code, price.list, tags[0], $.name ...)
    ///   CSV  → Excel gibi sütun harfi   (A, B, C ...)
    /// Okuyucular, mevcut Excel akışının kullandığı "satır dizisi" biçimini üretir; böylece güncelleme mantığı değişmez.
    /// </summary>
    public static class SourceReaders
    {
        // ------------------------------------------------------------ XML
        /// <summary>Ad alanlarını (xmlns) kaldırır ve önekleri '_' ile birleştirir (g:price → g_price), böylece XPath yazmak kolaylaşır.</summary>
        public static string NormalizeXml(string xml)
        {
            xml = Regex.Replace(xml, @"\sxmlns(:\w+)?=""[^""]*""", "");
            xml = Regex.Replace(xml, @"(</?)([A-Za-z_][\w\-]*):([A-Za-z_][\w\-]*)", "$1$2_$3");
            xml = Regex.Replace(xml, @"(\s)([A-Za-z_][\w\-]*):([A-Za-z_][\w\-]*)=", "$1$2_$3=");
            return xml;
        }

        static XDocument LoadXml(string file)
        {
            string text = ReadText(file);
            return XDocument.Parse(NormalizeXml(text), LoadOptions.None);
        }

        static IEnumerable<XElement> XmlRecords(XDocument doc, string recordPath)
        {
            if (string.IsNullOrWhiteSpace(recordPath)) return doc.Root == null ? new List<XElement>() : doc.Root.Elements();
            return doc.XPathSelectElements(recordPath.Trim());
        }

        static string XVal(XElement rec, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            try
            {
                object o = rec.XPathEvaluate(path.Trim());
                if (o is string) return (string)o;
                if (o is double) return ((double)o).ToString("R", U.INV);
                if (o is bool) return (bool)o ? "true" : "false";
                var seq = o as System.Collections.IEnumerable;
                if (seq != null)
                    foreach (var first in seq)
                    {
                        if (first is XElement) return ((XElement)first).Value.Trim();
                        if (first is XAttribute) return ((XAttribute)first).Value.Trim();
                        if (first is XText) return ((XText)first).Value.Trim();
                        return first == null ? "" : first.ToString();
                    }
            }
            catch { }
            return "";
        }

        /// <summary>İlk satır başlık (ColMap.Title), sonrası kayıtlar. Sütun i = i. alan.</summary>
        public static List<string[]> BuildXml(string file, SourceConfig eff)
        {
            var doc = LoadXml(file);
            var rows = new List<string[]> { eff.Columns.Select(c => c.Title ?? "").ToArray() };
            foreach (var rec in XmlRecords(doc, eff.RecordPath))
                rows.Add(eff.Columns.Select(c => XVal(rec, c.Path)).ToArray());
            return rows;
        }

        // ------------------------------------------------------------ JSON
        static IEnumerable<string> Tokens(string path)
        {
            path = (path ?? "").Trim();
            if (path.StartsWith("$")) path = path.Substring(1);
            foreach (Match m in Regex.Matches(path, @"([^.\[\]]+)|\[(\d+)\]"))
                yield return m.Groups[2].Success ? "[" + m.Groups[2].Value + "]" : m.Groups[1].Value;
        }

        static bool JStep(JsonElement cur, string tok, out JsonElement next)
        {
            next = default(JsonElement);
            if (tok.StartsWith("["))
            {
                int idx = int.Parse(tok.Substring(1, tok.Length - 2));
                if (cur.ValueKind != JsonValueKind.Array || idx >= cur.GetArrayLength()) return false;
                next = cur[idx]; return true;
            }
            if (cur.ValueKind != JsonValueKind.Object) return false;
            if (cur.TryGetProperty(tok, out next)) return true;
            foreach (var p in cur.EnumerateObject()) if (string.Equals(p.Name, tok, StringComparison.OrdinalIgnoreCase)) { next = p.Value; return true; }
            return false;
        }

        static string JStr(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.String: return (e.GetString() ?? "").Trim();
                case JsonValueKind.Number: return e.GetRawText();
                case JsonValueKind.True: return "true";
                case JsonValueKind.False: return "false";
                case JsonValueKind.Null: case JsonValueKind.Undefined: return "";
                default: return e.GetRawText();
            }
        }

        static string JVal(JsonElement rec, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            var cur = rec;
            foreach (var tok in Tokens(path)) { JsonElement n; if (!JStep(cur, tok, out n)) return ""; cur = n; }
            return JStr(cur);
        }

        static IEnumerable<JsonElement> JsonRecords(JsonElement root, string recordPath)
        {
            var cur = root;
            foreach (var tok in Tokens(recordPath)) { JsonElement n; if (!JStep(cur, tok, out n)) return new List<JsonElement>(); cur = n; }
            if (cur.ValueKind == JsonValueKind.Array) return cur.EnumerateArray().ToList();
            return new List<JsonElement> { cur };
        }

        public static List<string[]> BuildJson(string file, SourceConfig eff)
        {
            using (var doc = JsonDocument.Parse(ReadText(file), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
            {
                var rows = new List<string[]> { eff.Columns.Select(c => c.Title ?? "").ToArray() };
                foreach (var rec in JsonRecords(doc.RootElement, eff.RecordPath))
                    rows.Add(eff.Columns.Select(c => JVal(rec, c.Path)).ToArray());
                return rows;
            }
        }

        // ------------------------------------------------------------ CSV
        public static List<string[]> ReadCsv(string file, int maxCol)
        {
            string text = ReadText(file);
            int sc = text.Take(4000).Count(c => c == ';'), cc = text.Take(4000).Count(c => c == ','), tc = text.Take(4000).Count(c => c == '\t');
            char delim = tc > sc && tc > cc ? '\t' : sc >= cc ? ';' : ',';
            var rows = new List<string[]>(); var fields = new List<string>(); var sb = new StringBuilder(); bool q = false;
            Action endField = () => { fields.Add(sb.ToString()); sb.Clear(); };
            Action endRow = () =>
            {
                endField();
                var a = new string[maxCol + 1];
                for (int i = 0; i < a.Length; i++) a[i] = i < fields.Count ? fields[i] : "";
                rows.Add(a); fields.Clear();
            };
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (q)
                {
                    if (ch == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { sb.Append('"'); i++; } else q = false; }
                    else sb.Append(ch);
                }
                else if (ch == '"') q = true;
                else if (ch == delim) endField();
                else if (ch == '\r') { }
                else if (ch == '\n') endRow();
                else sb.Append(ch);
            }
            if (sb.Length > 0 || fields.Count > 0) endRow();
            return rows;
        }

        // ------------------------------------------------------------ ortak
        /// <summary>UTF-8 (BOM'lu/BOM'suz) olarak okur; geçersizse Windows-1254 (Türkçe) dener.</summary>
        public static string ReadText(string file)
        {
            byte[] b = File.ReadAllBytes(file);
            try { return new UTF8Encoding(false, true).GetString(b).TrimStart('\uFEFF'); }
            catch
            {
                try { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); return Encoding.GetEncoding(1254).GetString(b); }
                catch { return Encoding.UTF8.GetString(b); }
            }
        }

        /// <summary>İlk kaydın yapısını gösterir: hangi alan yolunu yazacağınızı anlamak için.</summary>
        public static string Sample(string file, SourceConfig cfg)
        {
            string f = (cfg.Format ?? "excel").ToLowerInvariant();
            if (f == "xml")
            {
                var doc = LoadXml(file);
                var recs = XmlRecords(doc, cfg.RecordPath).Take(2).ToList();
                if (recs.Count == 0) return "Kayıt bulunamadı. Kayıt yolunu (RecordPath) kontrol edin.\r\nKök eleman: " + (doc.Root == null ? "-" : doc.Root.Name.LocalName) +
                    "\r\nİlk alt elemanlar: " + string.Join(", ", (doc.Root == null ? new List<string>() : doc.Root.Elements().Select(e => e.Name.LocalName).Distinct().Take(10).ToList()));
                string t = string.Join("\r\n----\r\n", recs.Select(r => r.ToString()));
                return t.Length > 4000 ? t.Substring(0, 4000) + "\r\n..." : t;
            }
            if (f == "json")
            {
                using (var doc = JsonDocument.Parse(ReadText(file)))
                {
                    var recs = JsonRecords(doc.RootElement, cfg.RecordPath).Take(2).ToList();
                    if (recs.Count == 0) return "Kayıt bulunamadı. Kayıt yolunu kontrol edin.";
                    string t = string.Join("\r\n----\r\n", recs.Select(r => JsonSerializer.Serialize(r, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })));
                    return t.Length > 4000 ? t.Substring(0, 4000) + "\r\n..." : t;
                }
            }
            var rows = f == "csv" ? ReadCsv(file, 30) : XlsxReader.Read(file, cfg.Sheet, 1, 30);
            return string.Join("\r\n", rows.Take(8).Select(r => string.Join(" | ", r.Take(20))));
        }
    }
}
