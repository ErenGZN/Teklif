using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TeklifApp.Core
{
    public static class U
    {
        public static readonly CultureInfo TR = new CultureInfo("tr-TR");
        public static readonly CultureInfo EN = new CultureInfo("en-US");
        public static readonly CultureInfo INV = CultureInfo.InvariantCulture;

        /// <summary>"A"→0, "AB"→27</summary>
        public static int Col(string letters)
        {
            if (string.IsNullOrWhiteSpace(letters)) return -1;
            int n = 0;
            foreach (char ch in letters.Trim().ToUpperInvariant())
            {
                if (ch < 'A' || ch > 'Z') continue;
                n = n * 26 + (ch - 'A' + 1);
            }
            return n - 1;
        }

        public static string ColName(int idx)
        {
            idx++;
            var sb = new StringBuilder();
            while (idx > 0)
            {
                int r = (idx - 1) % 26;
                sb.Insert(0, (char)('A' + r));
                idx = (idx - 1) / 26;
            }
            return sb.ToString();
        }

        /// <summary>VBA SafeVal karşılığı.</summary>
        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\u00A0", "").Replace("\t", "").Replace("\r", "").Replace("\n", "").Trim();
        }

        /// <summary>VBA SafeNum karşılığı. Hatalı/boş değer 0 döner.</summary>
        public static double Num(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0;
            double v;
            if (double.TryParse(s.Trim(), NumberStyles.Float, INV, out v)) return v;
            string t = s.Replace("₺", "").Replace("$", "").Replace("€", "").Replace(" ", "").Replace("\u00A0", "");
            t = t.Replace(".", "").Replace(",", ".");
            if (double.TryParse(t, NumberStyles.Float, INV, out v)) return v;
            return 0;
        }

        public static bool TryNum(string s, out double v)
        {
            v = 0;
            if (string.IsNullOrWhiteSpace(s)) return false;
            if (double.TryParse(s.Trim(), NumberStyles.Float, INV, out v)) return true;
            string t = s.Replace(" ", "").Replace(".", "").Replace(",", ".");
            return double.TryParse(t, NumberStyles.Float, INV, out v);
        }

        public static bool TryDate(string s, out DateTime d)
        {
            d = DateTime.MinValue;
            if (string.IsNullOrWhiteSpace(s)) return false;
            double serial;
            if (double.TryParse(s.Trim(), NumberStyles.Float, INV, out serial))
            {
                if (serial < 1 || serial > 80000) return false;
                d = DateTime.FromOADate(serial).Date;
                return true;
            }
            return DateTime.TryParse(s.Trim(), TR, DateTimeStyles.None, out d);
        }

        public static string CurSymbol(string cur) => cur == "USD" ? "$" : cur == "EUR" ? "€" : "₺";
        public static string CurDisplay(string cur) => cur == "USD" ? "$-Dolar" : cur == "EUR" ? "€-Euro" : "₺-TL";

        public static string CurFromDisplay(string d)
        {
            if (d != null && d.StartsWith("$")) return "USD";
            if (d != null && d.StartsWith("€")) return "EUR";
            return "TL";
        }

        public static string Money(double v, string cur)
        {
            if (cur == "TL") return v.ToString("N2", TR) + " ₺";
            return CurSymbol(cur) + v.ToString("N2", EN);
        }

        public static string Money(double? v, string cur) => v.HasValue ? Money(v.Value, cur) : "";

        public static string Pct(double v) => (v * 100).ToString("0.##", TR) + "%";

        public static Color2 Hex(string hex)
        {
            return new Color2(hex);
        }
    }

    /// <summary>Sadece hex rengi System.Drawing.Color'a çevirmek için ince sarmalayıcı.</summary>
    public struct Color2
    {
        public System.Drawing.Color C;
        public Color2(string hex)
        {
            try { C = System.Drawing.ColorTranslator.FromHtml(hex); }
            catch { C = System.Drawing.Color.SteelBlue; }
        }
        public static implicit operator System.Drawing.Color(Color2 c) => c.C;
    }

    public static class Net
    {
        public static readonly HttpClient Http = CreateClient();

        static HttpClient CreateClient()
        {
            var h = new HttpClientHandler { AutomaticDecompression = System.Net.DecompressionMethods.All };
            var c = new HttpClient(h);
            c.Timeout = TimeSpan.FromMinutes(5);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("TeklifApp/" + AppInfo.Version);
            return c;
        }

        /// <summary>URL veya yerel dosya yolunu geçici dosyaya indirir/kopyalar. Dönen yol işlem sonunda silinmelidir.</summary>
        public static async Task<string> FetchToTemp(string urlOrPath, CancellationToken ct = default, string headers = null)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "teklifapp_" + Guid.NewGuid().ToString("N") + ".tmp");
            if (File.Exists(urlOrPath))
            {
                File.Copy(urlOrPath, tmp, true);
                return tmp;
            }
            var uri = new Uri(urlOrPath);
            var req = new HttpRequestMessage(HttpMethod.Get, uri);
            if (!string.IsNullOrWhiteSpace(headers))
                foreach (var line in headers.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int i = line.IndexOf(':'); if (i <= 0) continue;
                    req.Headers.TryAddWithoutValidation(line.Substring(0, i).Trim(), line.Substring(i + 1).Trim());
                }
            using (var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                using (var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
                using (var dst = File.Create(tmp))
                    await src.CopyToAsync(dst, ct).ConfigureAwait(false);
            }
            return tmp;
        }
    }
}
