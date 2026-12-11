using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TeklifApp.Core
{
    public static class AppInfo
    {
        static string ver;

        /// <summary>
        /// Çalışan sürüm: exe'nin sürümü (csproj &lt;Version&gt;) ile en son kurulan güncellemenin sürümünden büyük olanı.
        /// Böylece paket içindeki exe'nin sürüm numarası unutulmuş olsa bile güncelleme sonrası "güncel" görünür.
        /// </summary>
        public static string Version
        {
            get { if (ver == null) ver = Compute(); return ver; }
        }

        static string Compute()
        {
            System.Version best = new System.Version(1, 6, 0);
            try
            {
                var a = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version;
                if (a != null) best = new System.Version(a.Major, a.Minor, Math.Max(0, a.Build));
            }
            catch { }
            try
            {
                string f = Path.Combine(Paths.Root, "installed_version.txt");
                System.Version st;
                if (File.Exists(f) && System.Version.TryParse(File.ReadAllText(f).Trim(), out st) && st > best) best = st;
            }
            catch { }
            return best.ToString();
        }

        /// <summary>Güncelleme kurulmadan hemen önce çağrılır; yeni sürüm kaydedilir.</summary>
        public static void MarkInstalled(string v)
        {
            try { File.WriteAllText(Path.Combine(Paths.Root, "installed_version.txt"), v ?? ""); ver = null; } catch { }
        }
    }

    public static class Paths
    {
        /// <summary>Bu bilgisayara/kullanıcıya özel klasör: tercihler, çalışılan teklif, görsel önbelleği.</summary>
        public static readonly string LocalRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TeklifApp");
        /// <summary>
        /// PAYLAŞILAN veri klasörü: ayarlar, ürün/kur/maliyet verileri, kayıtlı teklifler. Varsayılan LocalRoot'tur.
        /// Ağda ortak kullanım için exe'nin yanındaki (veya bu bilgisayardaki) "veri_klasoru.txt" dosyası bir ağ klasörü gösterir.
        /// </summary>
        public static string Root;
        public static string RootNote = "";          // paylaşılan klasöre erişilemediyse açıklama
        public static string Profile = "Kurumsal";

        public static string PointerNextToExe => Path.Combine(AppContext.BaseDirectory, "veri_klasoru.txt");
        public static string PointerLocal => Path.Combine(LocalRoot, "veri_klasoru.txt");

        static string ReadPointer()
        {
            foreach (var p in new[] { PointerNextToExe, PointerLocal })
                try
                {
                    if (!File.Exists(p)) continue;
                    string t = (File.ReadAllLines(p).FirstOrDefault() ?? "").Trim().Trim('"');
                    if (t != "") return t;
                }
                catch { }
            return "";
        }

        static string ProfSub => Profile == "Kurumsal" ? "" : Path.Combine("Profiles", Profile);
        public static string Dir => Path.Combine(Root, ProfSub);                 // paylaşılan (form bazlı)
        public static string LocalDir => Path.Combine(LocalRoot, ProfSub);       // bu bilgisayara özel (form bazlı)
        public static string Data => Path.Combine(Dir, "Data");
        public static string Images => Path.Combine(LocalDir, "ImgCache");
        public static string SettingsFile => Path.Combine(Dir, "settings.json");
        public static string OfferFile => Path.Combine(LocalDir, "offer.json");   // çalışılan teklif herkese özeldir
        public static string PrefsFile => Path.Combine(LocalDir, "prefs.json");   // para birimi, tema (kullanıcıya özel)
        public static string LogFile => Path.Combine(Dir, "task.log");
        public static string StampFile => Path.Combine(Data, "stamp.txt");
        public static string GlobalFile => Path.Combine(Root, "app.json");        // uygulama adı (paylaşılan)
        public static string LocalFile => Path.Combine(LocalRoot, "local.json");  // son kullanılan form, ekran ölçekleme (kullanıcıya özel)
        public static string SharedAssets => Path.Combine(Root, "SharedAssets");

        static Paths()
        {
            Directory.CreateDirectory(LocalRoot);
            string target = ReadPointer();
            Root = LocalRoot;
            if (target != "")
            {
                try { Directory.CreateDirectory(target); Root = target; }
                catch (Exception ex) { RootNote = "Paylaşılan veri klasörüne erişilemedi (" + target + "): " + ex.Message + "\nGeçici olarak bu bilgisayardaki yerel klasör kullanılıyor."; }
            }
            Use("Kurumsal");
        }

        public static void Use(string profile)
        {
            Profile = profile;
            try { Directory.CreateDirectory(Dir); Directory.CreateDirectory(Data); } catch { }
            try { Directory.CreateDirectory(LocalDir); Directory.CreateDirectory(Images); } catch { }
        }

        /// <summary>
        /// Göreli yolları çözer: "Assets/..." uygulama klasörüne, "SharedAssets/..." paylaşılan veri klasörüne,
        /// "CustomImages/..." formun paylaşılan klasörüne göredir.
        /// </summary>
        public static string Res(string p)
        {
            if (string.IsNullOrWhiteSpace(p)) return "";
            if (Path.IsPathRooted(p)) return p;
            if (p.StartsWith("SharedAssets", StringComparison.OrdinalIgnoreCase)) return Path.Combine(Root, p);
            if (p.StartsWith("CustomImages", StringComparison.OrdinalIgnoreCase)) return Path.Combine(Dir, p);
            return Path.Combine(AppContext.BaseDirectory, p);
        }

        /// <summary>
        /// Ayarlarda seçilen bir görseli (logo, ikon...) paylaşılan klasöre kopyalar ve göreli yol döndürür;
        /// böylece başka bilgisayarlarda da aynı görsel görünür. Zaten uygulama içi veya paylaşılan yolsa dokunmaz.
        /// </summary>
        public static string Import(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            path = path.Trim();
            if (!Path.IsPathRooted(path)) return path;
            try
            {
                if (!File.Exists(path)) return path;
                string full = Path.GetFullPath(path);
                if (full.StartsWith(Path.GetFullPath(SharedAssets), StringComparison.OrdinalIgnoreCase)) return path;
                Directory.CreateDirectory(SharedAssets);
                string name = Guid.NewGuid().ToString("N").Substring(0, 8) + "_" + Path.GetFileName(path);
                File.Copy(path, Path.Combine(SharedAssets, name), true);
                return "SharedAssets/" + name;
            }
            catch { return path; }
        }

        /// <summary>Veri klasörü işaretini yazar (boş = varsayılan). Önce exe'nin yanına (tüm bilgisayarlar için), olmazsa bu bilgisayara.</summary>
        public static string SetPointer(string target)
        {
            string where = "";
            Action<string> write = p =>
            {
                if (string.IsNullOrWhiteSpace(target)) { if (File.Exists(p)) File.Delete(p); }
                else File.WriteAllText(p, target.Trim());
            };
            try { write(PointerNextToExe); where = "uygulama klasörü (tüm bilgisayarlar için)"; }
            catch { }
            try { write(PointerLocal); if (where == "") where = "bu bilgisayar"; }
            catch { }
            return where;
        }

        /// <summary>Mevcut ayar/veri/teklif dosyalarını yeni klasöre kopyalar (kullanıcıya özel dosyalar ve önbellek hariç).</summary>
        public static int CopyDataTo(string dst)
        {
            int n = 0;
            string src = Root;
            foreach (var f in Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(src.Length).TrimStart('\\', '/');
                string low = rel.ToLowerInvariant();
                if (low.Contains("imgcache") || low.EndsWith("offer.json") || low.EndsWith("prefs.json") || low.EndsWith("local.json") || low.EndsWith(".lock") || low.EndsWith("veri_klasoru.txt")) continue;
                string to = Path.Combine(dst, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(f, to, true); n++;
            }
            return n;
        }
    }

    /// <summary>Kullanıcıya (bilgisayara) özel tercihler: ağdaki ortak ayarları etkilemez.</summary>
    public class LocalPrefs
    {
        public string Currency { get; set; } = "TL";
        public string Theme { get; set; } = "Okyanus";
        public bool DarkMode { get; set; }
        public string CustomBack { get; set; } = "";
        public string CustomCard { get; set; } = "";
        public string CustomText { get; set; } = "";
        public string CustomAccent { get; set; } = "";
        public string CustomHeader { get; set; } = "";
    }

    /// <summary>Kayıtlı teklif durumu (Onaylandı, Beklemede...). Ayarlar > Teklif Durumları'ndan düzenlenir.</summary>
    /// <summary>Teklifteki bir görselin (logo, silik ikon, alt şerit görseli) kullanıcı ayarı: görünürlük, konum/boyut farkı, opaklık.</summary>
    public class ImgAdj
    {
        public bool Visible { get; set; } = true;
        public float Dx { get; set; }         // varsayılan konuma göre kayma
        public float Dy { get; set; }
        public float Dw { get; set; }         // varsayılan boyuta göre genişlik/yükseklik farkı
        public float Dh { get; set; }
        public int Alpha { get; set; } = -1;  // -1: varsayılan opaklık
    }

    /// <summary>Kullanıcının teklife eklediği ek görsel (sayfa üstüne veya alt şeride göre konumlanır).</summary>
    public class ExtraImage
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
        public string Anchor { get; set; } = "top";    // top: sayfa üstü | footer: alt şerit
        public float X { get; set; } = 40;
        public float Y { get; set; } = 40;
        public float W { get; set; } = 120;
        public float H { get; set; } = 120;
        public int Alpha { get; set; } = 100;
        public bool Visible { get; set; } = true;
    }

    /// <summary>E-posta şifresini ayar dosyasında düz metin olmaktan çıkarır (gizleme; ağ klasöründe tüm bilgisayarlarda çözülebilir).</summary>
    public static class Secret
    {
        static byte[] Key() { using (var sha = SHA256.Create()) return sha.ComputeHash(Encoding.UTF8.GetBytes("TeklifApp.Mail.v1")); }
        public static string Protect(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return "";
            using (var aes = Aes.Create())
            {
                aes.Key = Key(); aes.GenerateIV();
                using (var enc = aes.CreateEncryptor())
                {
                    var b = Encoding.UTF8.GetBytes(plain);
                    var c = enc.TransformFinalBlock(b, 0, b.Length);
                    var all = new byte[aes.IV.Length + c.Length];
                    Buffer.BlockCopy(aes.IV, 0, all, 0, aes.IV.Length); Buffer.BlockCopy(c, 0, all, aes.IV.Length, c.Length);
                    return Convert.ToBase64String(all);
                }
            }
        }
        public static string Unprotect(string enc)
        {
            if (string.IsNullOrEmpty(enc)) return "";
            try
            {
                var all = Convert.FromBase64String(enc);
                using (var aes = Aes.Create())
                {
                    aes.Key = Key();
                    var iv = new byte[16]; Buffer.BlockCopy(all, 0, iv, 0, 16); aes.IV = iv;
                    using (var dec = aes.CreateDecryptor()) return Encoding.UTF8.GetString(dec.TransformFinalBlock(all, 16, all.Length - 16));
                }
            }
            catch { return ""; }
        }
    }

    public class StatusItem
    {
        public string Name { get; set; } = "";
        public string Color { get; set; } = "#9E9E9E";
    }

    public class KarRange
    {
        public double Lo { get; set; }          // alt sınır (dahil)
        public double Hi { get; set; }          // üst sınır (hariç); 0 = sınırsız
        public double Rate { get; set; }        // kar oranı (0.5 = %50)
    }

    public class ColMap
    {
        public string Key { get; set; } = "";
        public string Title { get; set; } = "";
        public string Letter { get; set; } = "";     // Excel / CSV: sütun harfi
        public string Path { get; set; } = "";       // XML: XPath (kayda göre göreli), JSON: alan yolu (örn. price.list)
        public ColMap() { }
        public ColMap(string key, string title, string letter) { Key = key; Title = title; Letter = letter; }
    }

    public class SourceConfig
    {
        public string Name { get; set; } = "";
        public string Url { get; set; } = "";
        public string Sheet { get; set; } = "";
        public string Format { get; set; } = "excel";        // excel | xml | json | csv
        public string RecordPath { get; set; } = "";         // XML: kayıt elemanlarının XPath'i (//Product), JSON: dizinin yolu (data.items)
        public string Headers { get; set; } = "";            // isteğe bağlı HTTP başlıkları, her satırda "Başlık: değer" (API anahtarı vb.)
        public int HeaderRow { get; set; } = 1;
        public int DataStartRow { get; set; } = 2;
        public List<ColMap> Columns { get; set; } = new List<ColMap>();

        public int Idx(string key) => Columns.FindIndex(c => c.Key == key);
    }

    public class PriceGroup
    {
        public string Title { get; set; } = "";
        public string Variant { get; set; } = "";   // Maliyetler "Varyant Grubu" değeri
        public string PriceKey { get; set; } = "";  // Ürünler kaynağındaki fiyat anahtarı
        public string Color { get; set; } = "#4F81BD";
    }

    public class CategoryRate
    {
        public string Key { get; set; } = "";    // 01-Koltuk
        public string Name { get; set; } = "";   // Koltuk
        public double Faaliyet { get; set; }
        public double Nakliye { get; set; }
        public double Montaj { get; set; }
        public double Total => Faaliyet + Nakliye + Montaj;
    }

    public class Person
    {
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public string Phone { get; set; } = "";
    }

    public class LabelRow
    {
        public string Key { get; set; } = "";
        public string TL { get; set; } = "";
        public string USD { get; set; } = "";
        public string EUR { get; set; } = "";
        public LabelRow() { }
        public LabelRow(string k, string tl, string en) { Key = k; TL = tl; USD = en; EUR = en; }
    }

    public class TaskItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string Name { get; set; } = "";
        public string Job { get; set; } = "Tumu";        // Maliyet, Maliyetler, Calisma, Urunler, Kurlar, Tumu
        public bool Enabled { get; set; } = true;
        public string Unit { get; set; } = "Gün";        // Dakika, Saat, Gün, Hafta, Ay
        public int Every { get; set; } = 1;
        public string StartTime { get; set; } = "08:00";
    }

    public class AppSettings
    {
        public string AppName { get; set; } = "Teklif Formu";
        public string Theme { get; set; } = "Okyanus";      // 5 hazır tema + "Özel"
        public bool DarkMode { get; set; } = false;          // koyu mod (üstteki 🌙/☀ düğmesi)
        public string CustomBack { get; set; } = "#F0F3F7";
        public string CustomCard { get; set; } = "#FFFFFF";
        public string CustomText { get; set; } = "#20262E";
        public string CustomAccent { get; set; } = "#1F6F8B";
        public string CustomHeader { get; set; } = "#34495E";
        public int PriceDecimals { get; set; } = 0;          // Teklif çıktısında ondalık basamak (Excel'deki gibi 0)
        public string WideLogo { get; set; } = "Assets/logo.png";   // Not alanı üstündeki silik geniş logo
        public int WideLogoAlpha { get; set; } = 20;
        public List<string> FooterImages { get; set; } = new List<string>();   // teklifin altındaki görsel/ikon şeridi
        public string AppIcon { get; set; } = "";
        public string LeftLogo { get; set; } = "Assets/logo.png";
        public string RightLogo { get; set; } = "Assets/garanti.png";
        public string Watermark1 { get; set; } = "Assets/ikon1.png";
        public string Watermark2 { get; set; } = "Assets/ikon2.png";
        public string Watermark3 { get; set; } = "Assets/ikon3.png";
        public int WatermarkAlpha { get; set; } = 20;   // yüzde

        public string PwHash { get; set; } = "";
        public string PwSalt { get; set; } = "";

        public string ImageBaseUrl { get; set; } = "https://cdn.ayensoftware.com/burosit/Teklif_Gorsel/";
        public string ImageSuffix { get; set; } = ".jpg";

        public string UpdateManifestUrl { get; set; } = "";

        public string Currency { get; set; } = "TL";    // TL, USD, EUR
        public double Faaliyet { get; set; } = 0.14;    // Ürünler sekmesi üst alanı
        public double Nakliye { get; set; } = 0.05;
        public double Kdv { get; set; } = 0.10;
        public double Montaj { get; set; } = 0;                  // SSH formu
        public double OnlineIskonto { get; set; } = 0.25;        // Online formu: Ürünler sekmesindeki "Teklif" fiyatı iskontosu
        public string FormCode { get; set; } = "";               // SSH: alt bilgi kodu (BRS.FRM.260_REV1)
        public string DocBaseUrl { get; set; } = "https://cdn.ayensoftware.com/burosit/Urun_Dokumanlari/";
        public string DocSuffix { get; set; } = ".pdf";
        public List<KarRange> Ranges { get; set; } = new List<KarRange>();   // SSH: kar hesaplama aralıkları (Kabuller)
        public bool FormInit { get; set; } = false;
        public List<StatusItem> Statuses { get; set; } = new List<StatusItem>();
        public bool StatusInit { get; set; } = false;
        public Dictionary<string, ImgAdj> ImgAdjs { get; set; } = new Dictionary<string, ImgAdj>();   // logoL, logoR, wm1-3, wide, foot:<yol>
        public List<ExtraImage> ExtraImages { get; set; } = new List<ExtraImage>();
        public string MailHost { get; set; } = "";
        public int MailPort { get; set; } = 587;
        public bool MailSsl { get; set; } = true;
        public string MailUser { get; set; } = "";
        public string MailPassEnc { get; set; } = "";
        public string MailFrom { get; set; } = "";
        public string MailFromName { get; set; } = "";
        public string MailSubject { get; set; } = "{ad} - Fiyat Teklifi";
        public string MailBody { get; set; } = "Sayın yetkili,\r\n\r\n{ad} için hazırladığımız fiyat teklifimiz ekte yer almaktadır.\r\n\r\nİyi çalışmalar dileriz.";

        public ImgAdj Adj(string id)
        {
            ImgAdj a;
            if (!ImgAdjs.TryGetValue(id, out a)) { a = new ImgAdj(); ImgAdjs[id] = a; }
            return a;
        }
        public int DocKeyLength { get; set; } = 3;               // döküman linki için ürün kodunun ilk kaç hanesi (0 = tamamı)
        [System.Text.Json.Serialization.JsonIgnore] public string FormKind { get; set; } = "Kurumsal";

        public string CompanyText { get; set; } =
            "BÜROSİT BÜRO DONANIMLARI SAN.TİC.AŞ.\nAdres: Demirtaş Organize Sanayi Bölgesi Nilüfer sok. No:5, 16369 Osmangazi/Bursa\nTel: 444 16 06, ERTUĞRULGAZİ VD, No: 193 001 0131";

        public Dictionary<string, SourceConfig> Sources { get; set; } = new Dictionary<string, SourceConfig>();
        public List<PriceGroup> Groups { get; set; } = new List<PriceGroup>();
        public List<CategoryRate> Categories { get; set; } = new List<CategoryRate>();
        public List<Person> People { get; set; } = new List<Person>();
        public List<LabelRow> Labels { get; set; } = new List<LabelRow>();
        public List<TaskItem> Tasks { get; set; } = new List<TaskItem>();
        public bool TasksDirty { get; set; } = true;

        public static readonly HashSet<string> BuiltinLabels = new HashSet<string> {
            "title","projectName","projectNo","customer","authorized","tel","email","salesManager","date","colNo","colImage","colCode",
            "colDesc","colQty","colMaterial","colGroup","colList","colDisc","colTotal","sumTotal","vat","grand","note","noteText","lastPageText",
            "colVat","colUnitVat","colUnit","amount","discount","subtotal","reportTitle","telMail","company" };

        // ---------------------------------------------------------------
        public static AppSettings Load(string form = "Kurumsal")
        {
            AppSettings s = null;
            try
            {
                if (File.Exists(Paths.SettingsFile))
                    s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(Paths.SettingsFile, Encoding.UTF8));
            }
            catch { s = null; }
            if (s == null) s = new AppSettings();
            s.FormKind = form;
            s.EnsureDefaults();
            s.ApplyLocalPrefs();
            return s;
        }

        public void Save()
        {
            try
            {
                var opt = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(this, opt);
                string file = Paths.SettingsFile, tmp = file + "." + Environment.MachineName + ".tmp";
                using (FileLock.Acquire(file + ".lock"))        // ağdaki başka bilgisayar aynı anda yazıyorsa sıraya girer
                {
                    File.WriteAllText(tmp, json, Encoding.UTF8);
                    File.Move(tmp, file, true);
                }
                App.SettingsStamp = File.GetLastWriteTimeUtc(file);
            }
            catch { }
            try   // kullanıcıya özel tercihler (para birimi, tema) yalnızca bu bilgisayarda tutulur
            {
                var pr = new LocalPrefs { Currency = Currency, Theme = Theme, DarkMode = DarkMode, CustomBack = CustomBack, CustomCard = CustomCard, CustomText = CustomText, CustomAccent = CustomAccent, CustomHeader = CustomHeader };
                File.WriteAllText(Paths.PrefsFile, JsonSerializer.Serialize(pr), Encoding.UTF8);
            }
            catch { }
        }

        void ApplyLocalPrefs()
        {
            try
            {
                if (!File.Exists(Paths.PrefsFile)) return;
                var pr = JsonSerializer.Deserialize<LocalPrefs>(File.ReadAllText(Paths.PrefsFile, Encoding.UTF8));
                if (pr == null) return;
                Currency = pr.Currency; Theme = pr.Theme; DarkMode = pr.DarkMode;
                if (!string.IsNullOrEmpty(pr.CustomBack)) CustomBack = pr.CustomBack;
                if (!string.IsNullOrEmpty(pr.CustomCard)) CustomCard = pr.CustomCard;
                if (!string.IsNullOrEmpty(pr.CustomText)) CustomText = pr.CustomText;
                if (!string.IsNullOrEmpty(pr.CustomAccent)) CustomAccent = pr.CustomAccent;
                if (!string.IsNullOrEmpty(pr.CustomHeader)) CustomHeader = pr.CustomHeader;
            }
            catch { }
        }

        public string L(string key)
        {
            var r = Labels.FirstOrDefault(x => x.Key == key);
            if (r == null) return key;
            return Currency == "USD" ? r.USD : Currency == "EUR" ? r.EUR : r.TL;
        }

        public SourceConfig Src(string name) => Sources[name];

        void EnsureStatuses()
        {
            if (StatusInit) return;
            StatusInit = true;
            if (Statuses.Count == 0)
            {
                Statuses.Add(new StatusItem { Name = "Beklemede", Color = "#F0B400" });
                Statuses.Add(new StatusItem { Name = "Onaylandı", Color = "#2E9E5B" });
                Statuses.Add(new StatusItem { Name = "Reddedildi", Color = "#D64545" });
            }
        }

        public void EnsureDefaults()
        {
            EnsureCore();
            EnsureCurrencySources();
        }

        /// <summary>
        /// Ürünler için isteğe bağlı $ ve € fiyat listesi kaynakları (Urunler_USD, Urunler_EUR). Bağlantı girilmezse
        /// o para biriminde fiyatlar ₺ listesinin günlük kurla çevrilmesiyle hesaplanır. SSH formunda liste fiyatı olmadığı için yoktur.
        /// </summary>
        void EnsureCurrencySources()
        {
            if (FormKind == "SSH" || !Sources.ContainsKey("Urunler")) return;
            var u = Sources["Urunler"];
            foreach (var cur in new[] { "USD", "EUR" })
            {
                string key = "Urunler_" + cur;
                SourceConfig c;
                if (!Sources.TryGetValue(key, out c) || c == null)
                {
                    c = new SourceConfig { Name = key, Sheet = u.Sheet, HeaderRow = u.HeaderRow, DataStartRow = u.DataStartRow, Format = u.Format, RecordPath = u.RecordPath, Url = "" };
                    Sources[key] = c;
                }
                // ₺ listesindeki TÜM alanlar (ürün kodu, tanım, G, D, Y, açıklama, fiyatlar...) bu listede de ayarlanabilir; mevcut ayarlar korunur
                var cols = new List<ColMap>();
                foreach (var col in u.Columns)
                {
                    var ex = c.Columns.FirstOrDefault(x => x.Key == col.Key);
                    cols.Add(ex ?? new ColMap(col.Key, col.Title.Replace("Fiyatı", cur == "USD" ? "Fiyatı ($)" : "Fiyatı (€)").Replace("Fiyat", cur == "USD" ? "Fiyat ($)" : "Fiyat (€)"), col.Letter) { Path = col.Path });
                }
                c.Columns = cols;
            }
        }

        void EnsureCore()
        {
            EnsureStatuses();
            if (FormKind != "Kurumsal") { EnsureOtherDefaults(); return; }
            Func<string, string, int, int, SourceConfig> mk = (name, sheet, hr, ds) =>
                new SourceConfig { Name = name, Sheet = sheet, HeaderRow = hr, DataStartRow = ds };
            string baseUrl = "https://cdn.ayensoftware.com/burosit/FiyatListesi/";

            if (!Sources.ContainsKey("Maliyet") || Sources["Maliyet"].Columns.Count == 0)
            {
                var c = mk("Maliyet", "Maddeler", 1, 2);
                c.Url = baseUrl + "Bürosit Aylık Maliyet.xlsx";
                c.Columns.Add(new ColMap("kod", "Ürün Kodu", "A"));
                c.Columns.Add(new ColMap("malzeme", "Maliyet (Malzeme)", "AB"));
                c.Columns.Add(new ColMap("iscilik", "İşçilik", "AC"));
                Sources["Maliyet"] = c;
            }
            if (!Sources.ContainsKey("Maliyetler") || Sources["Maliyetler"].Columns.Count == 0)
            {
                var c = mk("Maliyetler", "Maliyetler", 2, 3);
                c.Url = baseUrl + "Bürosit Analiz.xlsx";
                string[] keys = { "no", "kod1", "kod2", "kod3", "varyant", "aciklama", "aciklama2", "mk1", "mk2", "mk3", "durum", "mkkod" };
                string[] titles = { "No", "Kod1", "Kod2", "Kod3", "Varyant Grubu", "Açıklama", "Açıklama 2", "MK1", "MK2", "MK3", "Durum", "Madde Kategori Kodu" };
                for (int i = 0; i < keys.Length; i++) c.Columns.Add(new ColMap(keys[i], titles[i], U.ColName(i)));
                Sources["Maliyetler"] = c;
            }
            if (!Sources.ContainsKey("Calisma") || Sources["Calisma"].Columns.Count == 0)
            {
                var c = mk("Calisma", "Çalışma Dosyası", 3, 4);
                c.Url = baseUrl + "Bürosit Analiz.xlsx";
                string[] keys = { "kod", "tanim", "mkat", "k1", "k2", "k3", "g", "d", "y", "aciklama", "dikkat" };
                string[] titles = { "Ürün Kodu", "Tanımı", "Madde Kategori", "Kırınım1", "Kırınım2", "Kırınım3", "G", "D", "Y", "AÇIKLAMA", "Dikkat" };
                for (int i = 0; i < keys.Length; i++) c.Columns.Add(new ColMap(keys[i], titles[i], U.ColName(i)));
                Sources["Calisma"] = c;
            }
            if (!Sources.ContainsKey("Urunler") || Sources["Urunler"].Columns.Count == 0)
            {
                var c = mk("Urunler", "", 2, 3);
                c.Url = baseUrl + "Burosit_Fiyat_Listesi.xlsx";
                c.Columns.Add(new ColMap("kod", "Ürün Kodu", "A"));
                c.Columns.Add(new ColMap("tanim", "Tanımı", "C"));
                c.Columns.Add(new ColMap("g", "G", "E"));
                c.Columns.Add(new ColMap("d", "D", "G"));
                c.Columns.Add(new ColMap("y", "Y", "I"));
                c.Columns.Add(new ColMap("aciklama", "Açıklama", "K"));
                c.Columns.Add(new ColMap("fiyat0", "Suni Deri Fiyatı", "S"));
                c.Columns.Add(new ColMap("fiyat1", "Kumaş Tip-1 Fiyatı", "U"));
                c.Columns.Add(new ColMap("fiyat2", "Kumaş Tip-2 Fiyatı", "W"));
                c.Columns.Add(new ColMap("fiyat3", "Doğal Deri Fiyatı", "Y"));
                Sources["Urunler"] = c;
            }
            if (!Sources.ContainsKey("Kurlar") || Sources["Kurlar"].Columns.Count == 0)
            {
                var c = mk("Kurlar", "", 1, 2);
                c.Url = baseUrl + "Kurlar.xlsx";
                c.Columns.Add(new ColMap("tarih", "Tarih", "A"));
                c.Columns.Add(new ColMap("usd", "USD", "B"));
                c.Columns.Add(new ColMap("eur", "EUR", "C"));
                c.Columns.Add(new ColMap("gbp", "GBP", "D"));
                Sources["Kurlar"] = c;
            }

            if (Groups.Count == 0)
            {
                Groups.Add(new PriceGroup { Title = "Suni Deri", Variant = "A-Suni Deri", PriceKey = "fiyat0", Color = "#4F81BD" });
                Groups.Add(new PriceGroup { Title = "Kumaş Tip-1", Variant = "A-Suni Deri", PriceKey = "fiyat1", Color = "#9BBB59" });
                Groups.Add(new PriceGroup { Title = "Kumaş Tip-2", Variant = "B-TİP 3 (ERA)", PriceKey = "fiyat2", Color = "#F79646" });
                Groups.Add(new PriceGroup { Title = "Doğal Deri", Variant = "C-TİP 4 (SYNERGY)", PriceKey = "fiyat3", Color = "#8064A2" });
            }
            if (Categories.Count == 0)
            {
                string[][] cats = { new[] { "01-Koltuk", "Koltuk" }, new[] { "02-Kanepe", "Kanepe" }, new[] { "03-Mobilya", "Mobilya" }, new[] { "04-Konferans", "Konferans" }, new[] { "05-Aksesuar", "Aksesuar" } };
                foreach (var c in cats) Categories.Add(new CategoryRate { Key = c[0], Name = c[1], Faaliyet = 0.14, Nakliye = 0.05, Montaj = 0 });
            }
            if (People.Count == 0)
            {
                string[][] p = {
                    new[]{"Muharrem ARSLAN","muharrem.arslan@burosit.com","0532 722 10 83"},
                    new[]{"Meral KABRAN","meral.kabran@burosit.com","0507 980 21 60"},
                    new[]{"İlhan BİLBEY","ilhan.bilbey@burosit.com","0533 355 11 75"},
                    new[]{"Vahit TÜRKÖZ","vahit.turkoz@burosit.com","0507 980 22 34"},
                    new[]{"Ziya TANOĞLU","ziya.tanoglu@burosit.com","0531 101 24 43"},
                    new[]{"Emine BAYAZIT","emine.bayazit@burosit.com","0507 980 21 02"},
                    new[]{"Gürkan İNCİ","gurkan.inci@burosit.com","0507 980 22 33"},
                    new[]{"Engin YURDOĞLU","engin.yurdoğlu@burosit.com","0507 980 22 19"},
                    new[]{"Vedat ÇAKIR","vedat.cakir@burosit.com","0507 980 22 49"},
                    new[]{"Eren GEZEN","eren.gezen@burosit.com","0507 980 21 20"} };
                foreach (var x in p) People.Add(new Person { Name = x[0], Email = x[1], Phone = x[2] });
            }
            if (Labels.Count == 0)
            {
                Labels.Add(new LabelRow("title", "PROJE ÜRÜN LİSTESİ", "PROJECT PRODUCT LIST"));
                Labels.Add(new LabelRow("projectName", "PROJE ADI :", "PROJECT NAME:"));
                Labels.Add(new LabelRow("projectNo", "PROJE NO :", "PROJECT NO:"));
                Labels.Add(new LabelRow("customer", "MÜŞTERİ TANIMI :", "CUSTOMER DESCRIPTION:"));
                Labels.Add(new LabelRow("authorized", "YETKİLİ KİŞİ", "AUTHORIZED PERSON"));
                Labels.Add(new LabelRow("tel", "Tel:", "Phone:"));
                Labels.Add(new LabelRow("email", "e-posta :", "e-mail :"));
                Labels.Add(new LabelRow("salesManager", "Satış Yöneticisi", "Sales Manager"));
                Labels.Add(new LabelRow("date", "Tarih :", "Date :"));
                Labels.Add(new LabelRow("colNo", "SIRA", "NO"));
                Labels.Add(new LabelRow("colImage", "ÜRÜN GÖRSELİ", "PRODUCT PHOTO"));
                Labels.Add(new LabelRow("colCode", "ÜRÜN KODU", "PRODUCT CODE"));
                Labels.Add(new LabelRow("colDesc", "ÜRÜN TANIMI", "PRODUCT DESCRIPTION"));
                Labels.Add(new LabelRow("colQty", "MİKTAR", "QUANTITY"));
                Labels.Add(new LabelRow("colMaterial", "MALZEME", "MATERIAL"));
                Labels.Add(new LabelRow("colGroup", "ÜRÜN GRUP", "PRODUCT GROUP"));
                Labels.Add(new LabelRow("colList", "LİSTE BİRİM FİYATI", "LIST UNIT PRICE"));
                Labels.Add(new LabelRow("colDisc", "İSKONTOLU BİRİM FİYATI", "DISCOUNTED UNIT PRICE"));
                Labels.Add(new LabelRow("colTotal", "GENEL TOPLAM", "TOTAL"));
                Labels.Add(new LabelRow("sumTotal", "TOPLAM", "TOTAL"));
                Labels.Add(new LabelRow("vat", "KDV", "VAT"));
                Labels.Add(new LabelRow("grand", "GENEL TOPLAM", "GRAND TOTAL"));
                Labels.Add(new LabelRow("note", "NOT:", "NOTE:"));
                Labels.Add(new LabelRow("noteText",
                    "Çalışma Koşullarımız;\n1-KDV dahil değildir, nakliye dahildir.\n2-Ürünlerimiz 3 yıl garantilidir.\n3-Fiyat teklifimiz 2026 yıl Nisan ayı sonuna kadar geçerlidir.\n4-Ödeme Sipariş ile birlikte %50 peşin kalan sevkiyatta nakit",
                    "Our Terms;\n1-VAT is not included, delivery is included.\n2-Our products have a 3-year warranty.\n3-Our offer is valid until the end of April 2026.\n4-Payment: 50% in advance with the order, the balance in cash upon shipment."));
                Labels.Add(new LabelRow("lastPageText", "", ""));
            }
            if (FooterImages.Count == 0)
                FooterImages.AddRange(new[] { "Assets/garanti.png", "Assets/alt_serit.png", "Assets/alt_ikon1.png", "Assets/alt_ikon2.png", "Assets/alt_ikon3.png" });
            if (Tasks.Count == 0)
            {
                Tasks.Add(new TaskItem { Name = "Tüm verileri güncelle", Job = "Tumu", Unit = "Gün", Every = 1, StartTime = "08:00", Enabled = true });
                Tasks.Add(new TaskItem { Name = "Günlük kurları kaydet", Job = "Kurlar", Unit = "Gün", Every = 1, StartTime = "16:00", Enabled = true });
            }
        }

        // ------------- Online / SSH formları için varsayılanlar -------------
        void EnsureOtherDefaults()
        {
            bool ssh = FormKind == "SSH";
            string baseUrl = "https://cdn.ayensoftware.com/burosit/FiyatListesi/";
            Func<string, string, int, int, SourceConfig> mk = (name, sheet, hr, ds) => new SourceConfig { Name = name, Sheet = sheet, HeaderRow = hr, DataStartRow = ds };

            if (!FormInit)
            {
                FormInit = true;
                ImageBaseUrl = ssh ? "https://cdn.ayensoftware.com/burosit/Teklif_Gorsel/" : "https://cdn.ayensoftware.com/burosit/Urun_Gorselleri/";
                ImageSuffix = ssh ? ".jpg" : "-1.jpg";
                Kdv = ssh ? 0.20 : 0.10;
                Faaliyet = 0.14; Nakliye = ssh ? 0.04 : 0.10; Montaj = 0;
                FormCode = ssh ? "BRS.FRM.260_REV1" : "";
                if (ssh)
                {
                    Ranges = new List<KarRange> { new KarRange { Lo = 0, Hi = 200, Rate = 0.5 }, new KarRange { Lo = 200, Hi = 500, Rate = 0.6 },
                        new KarRange { Lo = 500, Hi = 2000, Rate = 1.0 }, new KarRange { Lo = 2000, Hi = 0, Rate = 1.5 } };
                    People = new List<Person> { new Person { Name = "Teknik Servis", Email = "teknik.servis@burosit.com", Phone = "0531 101 24 75" } };
                }
                Labels.Clear(); Tasks.Clear(); Sources.Clear();
            }
            if (!ssh && (!Sources.ContainsKey("Urunler") || Sources["Urunler"].Columns.Count == 0))
            {   // Online: Ürünler sekmesi C-J ← linkteki A-H
                var c = mk("Urunler", "", 1, 2); c.Url = baseUrl + "Online_Fiyat_Listesi.xlsx";
                c.Columns.Add(new ColMap("kategori", "Kategori", "A")); c.Columns.Add(new ColMap("kod2", "No", "B"));
                c.Columns.Add(new ColMap("kod", "Varyant No", "C")); c.Columns.Add(new ColMap("v2", "Varyant No2", "D"));
                c.Columns.Add(new ColMap("v3", "Varyant No 3", "E")); c.Columns.Add(new ColMap("tanim", "Online Açıklama", "F"));
                c.Columns.Add(new ColMap("renk", "Online Renk", "G")); c.Columns.Add(new ColMap("fiyat0", "Online Satış Fiyatı", "H"));
                Sources["Urunler"] = c;
            }
            if (ssh && (!Sources.ContainsKey("Urunler") || Sources["Urunler"].Columns.Count == 0))
            {   // SSH: Ürünler sekmesi E-J ← linkteki E-J (Parça Kodu, Tanımı, Malzeme, İşçilik)
                var c = mk("Urunler", "", 2, 3); c.Url = baseUrl + "SSH_Parca_Listesi.xlsx";
                c.Columns.Add(new ColMap("kod", "Parça Kodu", "E")); c.Columns.Add(new ColMap("tanim", "Tanımı", "G"));
                c.Columns.Add(new ColMap("malzeme", "Malzeme", "I")); c.Columns.Add(new ColMap("iscilik", "İşçilik", "J"));
                Sources["Urunler"] = c;
            }
            if (!ssh && (!Sources.ContainsKey("Maliyet") || Sources["Maliyet"].Columns.Count == 0))
            {
                var c = mk("Maliyet", "Maddeler", 1, 2); c.Url = baseUrl + "Bürosit Aylık Maliyet.xlsx";
                c.Columns.Add(new ColMap("kod", "Ürün Kodu", "A")); c.Columns.Add(new ColMap("malzeme", "Maliyet (Malzeme)", "AB")); c.Columns.Add(new ColMap("iscilik", "İşçilik", "AC"));
                Sources["Maliyet"] = c;
            }
            if (!Sources.ContainsKey("Kurlar") || Sources["Kurlar"].Columns.Count == 0)
            {
                var c = mk("Kurlar", "", 1, 2); c.Url = baseUrl + "Kurlar.xlsx";
                c.Columns.Add(new ColMap("tarih", "Tarih", "A")); c.Columns.Add(new ColMap("usd", "USD", "B")); c.Columns.Add(new ColMap("eur", "EUR", "C")); c.Columns.Add(new ColMap("gbp", "GBP", "D"));
                Sources["Kurlar"] = c;
            }
            if (Ranges.Count == 0 && ssh) Ranges.Add(new KarRange { Lo = 0, Hi = 0, Rate = 0.5 });
            if (People.Count == 0)
                foreach (var x in new AppSettings().DefaultPeople()) People.Add(x);
            if (FooterImages.Count == 0)
                FooterImages.AddRange(new[] { "Assets/garanti.png", "Assets/alt_serit.png", "Assets/alt_ikon1.png", "Assets/alt_ikon2.png", "Assets/alt_ikon3.png" });
            if (Labels.Count == 0) Labels.AddRange(DefaultLabels(ssh));
            if (Tasks.Count == 0)
            {
                Tasks.Add(new TaskItem { Name = "Tüm verileri güncelle", Job = "Tumu", Unit = "Gün", Every = 1, StartTime = "08:00", Enabled = true });
                Tasks.Add(new TaskItem { Name = "Günlük kurları kaydet", Job = "Kurlar", Unit = "Gün", Every = 1, StartTime = "16:00", Enabled = true });
            }
        }

        public List<Person> DefaultPeople()
        {
            var l = new List<Person>();
            string[][] p = { new[]{"Muharrem ARSLAN","muharrem.arslan@burosit.com","0532 722 10 83"}, new[]{"Meral KABRAN","meral.kabran@burosit.com","0507 980 21 60"},
                new[]{"İlhan BİLBEY","ilhan.bilbey@burosit.com","0533 355 11 75"}, new[]{"Vahit TÜRKÖZ","vahit.turkoz@burosit.com","0507 980 22 34"},
                new[]{"Ziya TANOĞLU","ziya.tanoglu@burosit.com","0531 101 24 43"}, new[]{"Emine BAYAZIT","emine.bayazit@burosit.com","0507 980 21 02"},
                new[]{"Gürkan İNCİ","gurkan.inci@burosit.com","0507 980 22 33"}, new[]{"Engin YURDOĞLU","engin.yurdoglu@burosit.com","0507 980 22 19"},
                new[]{"Vedat ÇAKIR","vedat.cakir@burosit.com","0507 980 22 49"}, new[]{"Eren GEZEN","eren.gezen@burosit.com","0507 980 21 20"} };
            foreach (var x in p) l.Add(new Person { Name = x[0], Email = x[1], Phone = x[2] });
            return l;
        }

        static List<LabelRow> DefaultLabels(bool ssh)
        {
            const string note = "   Fiyat teklifi iletilen tarih itibarı ile 14 gün geçerlidir.   \n   Ödemeyi aşağıda paylaşılan banka bilgilerine havale olarak iletebilirsiniz.\n     Banka Bilgileri : Yapı Kredi\n     Hesap Sahibi: BÜROSİT BÜRO DONANIMLARI SAN. TİC. A.Ş.\n     IBAN Numarası: TR500006701000000071093699";
            const string noteEn = "   This quotation is valid for 14 days from the date it was issued.   \n   You can pay by bank transfer to the account below.\n     Bank: Yapı Kredi\n     Account Holder: BÜROSİT BÜRO DONANIMLARI SAN. TİC. A.Ş.\n     IBAN: TR500006701000000071093699";
            Func<string, string, LabelRow> L = (k, t) => new LabelRow(k, t, t);   // Excel'deki metinler zaten TR/EN karışıktır
            var l = new List<LabelRow>();
            l.Add(L("title", ssh ? "BÜROSİT SSH FİYAT TEKLİFİ" : "BÜROSİT FİYAT TEKLİFİ"));
            l.Add(L("date", "Tarih / Date:")); l.Add(L("projectName", "FİRMA ADI / COMPANY NAME:")); l.Add(L("authorized", "YETKİLİ KİŞİ / AUTHORITY :"));
            l.Add(L("tel", "Tel:")); l.Add(L("email", "e-mail:")); l.Add(L("telMail", "Tel / e-mail:")); l.Add(L("salesManager", "Satış Yöneticisi /\nSales Supervisor:"));
            l.Add(L("reportTitle", "TEKNİK SERVİS RAPORU"));
            l.Add(L("colNo", ssh ? "No" : "")); l.Add(L("colImage", ssh ? "Görsel" : "ÜRÜN GÖRSELİ\nProduct Photo")); l.Add(L("colCode", "ÜRÜN KODU\nProduct Code"));
            l.Add(L("colDesc", "ÜRÜN TANIMI / AÇIKLAMA / RENK BİLGİLERİ\nProduct Description")); l.Add(L("colQty", "MİKTAR\nQuantity"));
            l.Add(L("colList", "BİRİM LİSTE FİYATI")); l.Add(L("colDisc", "BİRİM İSKONTOLU FİYATI")); l.Add(L("colVat", "%10 KDV")); l.Add(L("colUnitVat", "BİRİM KDV DAHİL TOPLAM"));
            l.Add(L("colUnit", "BİRİM FİYAT\nUnit Price")); l.Add(L("colTotal", ssh ? "TOPLAM FİYAT\nTotal" : "GENEL TOPLAM"));
            l.Add(L("amount", "TUTAR / AMOUNT")); l.Add(L("discount", "İSKONTO / DISCOUNT")); l.Add(L("subtotal", "ALT TOPLAM / SUB-TOTAL"));
            l.Add(L("sumTotal", "ARA TOPLAM")); l.Add(L("vat", ssh ? "KDV" : "KDV")); l.Add(L("grand", ssh ? "GENEL TOPLAM / FINAL TOTAL" : "TOPLAM"));
            l.Add(L("note", "NOT:")); l.Add(new LabelRow("noteText", note, noteEn));
            return l;
        }

        // ------------- şifre -------------
        public bool CheckPassword(string pw)
        {
            if (string.IsNullOrEmpty(PwHash)) return pw == "1234";   // varsayılan şifre: ilk girişte değiştirin
            return Hash(pw, PwSalt) == PwHash;
        }

        public void SetPassword(string pw)
        {
            PwSalt = Guid.NewGuid().ToString("N");
            PwHash = Hash(pw, PwSalt);
        }

        static string Hash(string pw, string salt)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(salt + "|" + pw)));
        }
    }
}
