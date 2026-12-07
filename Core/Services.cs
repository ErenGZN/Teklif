using System;
using System.Net.Http;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TeklifApp.Core
{
    // =====================================================================
    //  ÜRÜN GÖRSELLERİ: (Ayarlardaki link + ürün kodu + .jpg) adresinden indirilir,
    //  diske önbelleklenir; tabloda link değil görselin kendisi gösterilir.
    // =====================================================================
    public static class ImageService
    {
        static readonly ConcurrentDictionary<string, Image> mem = new ConcurrentDictionary<string, Image>();
        static readonly ConcurrentDictionary<string, bool> failed = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        static readonly ConcurrentDictionary<string, bool> pending = new ConcurrentDictionary<string, bool>();
        static readonly SemaphoreSlim sem = new SemaphoreSlim(6, 6);

        /// <summary>Bir görsel yüklendiğinde tetiklenir (arka plan iş parçacığından).</summary>
        public static event Action<string> Loaded;

        public static string UrlFor(string kod) => App.Settings.ImageBaseUrl + kod + App.Settings.ImageSuffix;

        static string CachePath(string kod)
        {
            string safe = new string(kod.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
            return Path.Combine(Paths.Images, safe + ".img");
        }

        public static void ClearCache()
        {
            foreach (var im in mem.Values) { try { im.Dispose(); } catch { } }
            mem.Clear(); failed.Clear(); pending.Clear();
            try { foreach (var f in Directory.GetFiles(Paths.Images)) File.Delete(f); } catch { }
        }

        public static void ForgetFailures() { failed.Clear(); }

        /// <summary>Form değişince bellekteki küçük resimler atılır (disk önbelleği her formda ayrıdır).</summary>
        public static void ClearMemory()
        {
            foreach (var im in mem.Values) { try { im.Dispose(); } catch { } }
            mem.Clear(); failed.Clear(); pending.Clear();
        }

        /// <summary>Küçük resmi döndürür; henüz yoksa null döner ve arka planda yüklemeyi başlatır.</summary>
        public static Image Get(string kod, int maxH)
        {
            if (string.IsNullOrEmpty(kod) || kod.StartsWith(CustomItem.Prefix)) return null;
            string key = kod + "|" + maxH;
            Image im;
            if (mem.TryGetValue(key, out im)) return im;
            if (failed.ContainsKey(kod)) return null;
            if (pending.TryAdd(key, true))
                Task.Run(() => LoadThumb(kod, maxH, key));
            return null;
        }

        static async Task<bool> EnsureFile(string kod)
        {
            if (kod.StartsWith(CustomItem.Prefix)) return true;      // özel ürünün görseli yerel dosyadır
            string path = CachePath(kod);
            if (File.Exists(path) && new FileInfo(path).Length > 0) return true;
            try
            {
                using (var resp = await Net.Http.GetAsync(UrlFor(kod)).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return false;
                    byte[] data = await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    if (data.Length < 100) return false;
                    using (var ms = new MemoryStream(data)) { using (Image.FromStream(ms)) { } }   // geçerli görsel mi?
                    File.WriteAllBytes(path, data);
                    return true;
                }
            }
            catch { return false; }
        }

        static async Task LoadThumb(string kod, int maxH, string key)
        {
            await sem.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!await EnsureFile(kod).ConfigureAwait(false)) { failed[kod] = true; return; }
                var thumb = LoadFileScaled(CachePath(kod), maxH);
                if (thumb == null) { failed[kod] = true; return; }
                mem[key] = thumb;
                Loaded?.Invoke(kod);
            }
            catch { failed[kod] = true; }
            finally { bool b; pending.TryRemove(key, out b); sem.Release(); }
        }

        static Image LoadFileScaled(string path, int maxH)
        {
            try
            {
                byte[] data = File.ReadAllBytes(path);
                using (var ms = new MemoryStream(data))
                using (var src = Image.FromStream(ms))
                {
                    double sc = Math.Min(1.0, (double)maxH / src.Height);
                    int w = Math.Max(1, (int)(src.Width * sc)), h = Math.Max(1, (int)(src.Height * sc));
                    var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(src, 0, 0, w, h);
                    }
                    return bmp;
                }
            }
            catch { return null; }
        }

        /// <summary>PDF için: tüm ürün görsellerinin indirilmesini bekler.</summary>
        public static async Task PrefetchAsync(IEnumerable<string> kodlar)
        {
            var tasks = kodlar.Distinct().Select(async k =>
            {
                await sem.WaitAsync().ConfigureAwait(false);
                try { if (!await EnsureFile(k).ConfigureAwait(false)) failed[k] = true; }
                finally { sem.Release(); }
            });
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }

        /// <summary>PDF için yüksek çözünürlüklü görsel (önbellekten). Yoksa null.</summary>
        public static Image Full(string kod, int maxH = 300)
        {
            string p = CachePath(kod);
            return File.Exists(p) ? LoadFileScaled(p, maxH) : null;
        }
    }

    // =====================================================================
    //  SÜRÜM GÜNCELLEME
    //  Manifest (JSON):  { "version": "1.0.1", "url": "https://.../TeklifApp.zip", "notes": "..." }
    // =====================================================================
    public class UpdateInfo
    {
        public string Version { get; set; } = "";
        public string Url { get; set; } = "";
        public string Notes { get; set; } = "";
    }

    public static class UpdateService
    {
        public static async Task<UpdateInfo> CheckAsync()
        {
            string url = App.Settings.UpdateManifestUrl;
            if (string.IsNullOrWhiteSpace(url)) throw new Exception("Güncelleme bağlantısı ayarlanmamış (Ayarlar > Genel > Sürüm güncelleme bağlantısı).");
            string json;
            string local = LocalPath(url);
            if (local != null) json = File.ReadAllText(local, Encoding.UTF8);     // test için yerel dosya yolu da kabul edilir
            else json = await Net.Http.GetStringAsync(url).ConfigureAwait(false);
            var info = JsonSerializer.Deserialize<UpdateInfo>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (info == null || string.IsNullOrEmpty(info.Version)) throw new Exception("Güncelleme bilgisi okunamadı.");
            return info;
        }

        /// <summary>C:\yol\guncelleme.json veya file:/// adresini yerel yola çevirir; URL ise null.</summary>
        public static string LocalPath(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim().Trim('"');
            try { if (s.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) s = new Uri(s).LocalPath; } catch { }
            return File.Exists(s) ? s : null;
        }

        public static bool IsNewer(string remote)
        {
            Version r, l;
            if (!Version.TryParse(remote, out r) || !Version.TryParse(AppInfo.Version, out l)) return false;
            return r > l;
        }

        /// <summary>Yeni sürümü indirir, eski dosyaları siler, yenisini kurar ve uygulamayı yeniden başlatır.</summary>
        public static async Task InstallAsync(UpdateInfo info, Action<string> progress)
        {
            string work = Path.Combine(Path.GetTempPath(), "teklifapp_update_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(work);
            string zip = Path.Combine(work, "update.zip");
            string extract = Path.Combine(work, "new");

            progress?.Invoke("Yeni sürüm indiriliyor...");
            string localZip = LocalPath(info.Url);
            if (localZip == null && !string.IsNullOrWhiteSpace(info.Url) && !info.Url.Contains("://"))
            {   // göreli yol: manifest dosyasının yanındaki zip
                string m = LocalPath(App.Settings.UpdateManifestUrl);
                if (m != null) localZip = LocalPath(Path.Combine(Path.GetDirectoryName(m), info.Url));
            }
            if (localZip != null) File.Copy(localZip, zip, true);
            else
                using (var resp = await Net.Http.GetAsync(info.Url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    resp.EnsureSuccessStatusCode();
                    using (var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var dst = File.Create(zip))
                        await src.CopyToAsync(dst).ConfigureAwait(false);
                }
            progress?.Invoke("Paket açılıyor...");
            ZipFile.ExtractToDirectory(zip, extract, true);

            // Zip içinde tek bir üst klasör varsa onu kök kabul et
            string root = extract;
            var dirs = Directory.GetDirectories(extract);
            if (Directory.GetFiles(extract).Length == 0 && dirs.Length == 1) root = dirs[0];
            if (!File.Exists(Path.Combine(root, "TeklifApp.exe"))) throw new Exception("Güncelleme paketinde TeklifApp.exe bulunamadı.");

            string appDir = AppContext.BaseDirectory.TrimEnd('\\', '/');
            string exe = Path.Combine(appDir, "TeklifApp.exe");
            int pid = Process.GetCurrentProcess().Id;

            // Kullanıcı verileri %AppData%\TeklifApp altında olduğu için uygulama klasörü güvenle silinebilir.
            string cmd = Path.Combine(work, "update.cmd");
            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine(":wait");
            sb.AppendLine("tasklist /FI \"PID eq " + pid + "\" 2>nul | find \"" + pid + "\" >nul");
            sb.AppendLine("if not errorlevel 1 ( timeout /t 1 /nobreak >nul & goto wait )");
            sb.AppendLine("for /d %%D in (\"" + appDir + "\\*\") do rd /s /q \"%%D\"");
            sb.AppendLine("del /q \"" + appDir + "\\*.*\" >nul 2>&1");
            sb.AppendLine("xcopy \"" + root + "\\*\" \"" + appDir + "\\\" /E /I /Y /Q >nul");
            sb.AppendLine("start \"\" \"" + exe + "\"");
            sb.AppendLine("rd /s /q \"" + work + "\"");
            File.WriteAllText(cmd, sb.ToString(), new UTF8Encoding(false));

            AppInfo.MarkInstalled(info.Version);   // yeni sürüm kaydedilir: yeniden başlayınca "güncel" görünür
            progress?.Invoke("Kuruluyor, uygulama yeniden başlatılacak...");
            Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + cmd + "\"") { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
        }
    }

    // =====================================================================
    //  BASİT PDF YAZICI (sayfalar JPEG görsel olarak gömülür; harici kütüphane gerekmez)
    // =====================================================================
    public static class PdfWriter
    {
        public static byte[] ToJpeg(Bitmap bmp, long quality = 92)
        {
            var enc = ImageCodecInfo.GetImageEncoders().First(e => e.MimeType == "image/jpeg");
            var ps = new EncoderParameters(1);
            ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, enc, ps);
                return ms.ToArray();
            }
        }

        /// <summary>Her bitmap bir A4 sayfası olur (portre: 595x842 pt).</summary>
        public static void Save(string path, List<Bitmap> pages, double pw = 595.28, double ph = 841.89)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            using (var fs = File.Create(path))
            {
                var offsets = new List<long>();
                Action<string> w = s => { var b = Encoding.ASCII.GetBytes(s); fs.Write(b, 0, b.Length); };
                Action<int> begin = n => { while (offsets.Count < n) offsets.Add(0); offsets[n - 1] = fs.Position; w(n + " 0 obj\n"); };

                w("%PDF-1.4\n%\u00e2\u00e3\u00cf\u00d3\n");
                int n0 = pages.Count;
                // 1 = Catalog, 2 = Pages, sonra her sayfa için 3 nesne (Page, Content, Image)
                begin(1); w("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
                begin(2);
                var kids = string.Join(" ", Enumerable.Range(0, n0).Select(i => (3 + i * 3) + " 0 R"));
                w("<< /Type /Pages /Count " + n0 + " /Kids [" + kids + "] >>\nendobj\n");

                for (int i = 0; i < n0; i++)
                {
                    int pg = 3 + i * 3, ct = pg + 1, im = pg + 2;
                    byte[] jpg = ToJpeg(pages[i]);
                    begin(pg);
                    w("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + pw.ToString("0.##", ci) + " " + ph.ToString("0.##", ci) + "] " +
                      "/Resources << /XObject << /Im0 " + im + " 0 R >> >> /Contents " + ct + " 0 R >>\nendobj\n");
                    string content = "q " + pw.ToString("0.##", ci) + " 0 0 " + ph.ToString("0.##", ci) + " 0 0 cm /Im0 Do Q";
                    begin(ct);
                    w("<< /Length " + content.Length + " >>\nstream\n" + content + "\nendstream\nendobj\n");
                    begin(im);
                    w("<< /Type /XObject /Subtype /Image /Width " + pages[i].Width + " /Height " + pages[i].Height +
                      " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length " + jpg.Length + " >>\nstream\n");
                    fs.Write(jpg, 0, jpg.Length);
                    w("\nendstream\nendobj\n");
                }

                long xref = fs.Position;
                int total = offsets.Count + 1;
                w("xref\n0 " + total + "\n0000000000 65535 f \n");
                foreach (var o in offsets) w(o.ToString("0000000000") + " 00000 n \n");
                w("trailer\n<< /Size " + total + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF");
            }
        }
    }
}
