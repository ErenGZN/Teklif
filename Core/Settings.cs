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
            System.Version best = new System.Version(1, 1, 0);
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
        public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TeklifApp");
        public static string Data => Path.Combine(Root, "Data");
        public static string Images => Path.Combine(Root, "ImgCache");
        public static string SettingsFile => Path.Combine(Root, "settings.json");
        public static string OfferFile => Path.Combine(Root, "offer.json");
        public static string LogFile => Path.Combine(Root, "task.log");
        public static string StampFile => Path.Combine(Data, "stamp.txt");

        static Paths()
        {
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(Data);
            Directory.CreateDirectory(Images);
        }

        /// <summary>Göreli yolları uygulama klasörüne göre çözer (Assets/logo.png gibi).</summary>
        public static string Res(string p)
        {
            if (string.IsNullOrWhiteSpace(p)) return "";
            return Path.IsPathRooted(p) ? p : Path.Combine(AppContext.BaseDirectory, p);
        }
    }

    public class ColMap
    {
        public string Key { get; set; } = "";
        public string Title { get; set; } = "";
        public string Letter { get; set; } = "";
        public ColMap() { }
        public ColMap(string key, string title, string letter) { Key = key; Title = title; Letter = letter; }
    }

    public class SourceConfig
    {
        public string Name { get; set; } = "";
        public string Url { get; set; } = "";
        public string Sheet { get; set; } = "";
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
            "colDesc","colQty","colMaterial","colGroup","colList","colDisc","colTotal","sumTotal","vat","grand","note","noteText","lastPageText" };

        // ---------------------------------------------------------------
        public static AppSettings Load()
        {
            AppSettings s = null;
            try
            {
                if (File.Exists(Paths.SettingsFile))
                    s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(Paths.SettingsFile, Encoding.UTF8));
            }
            catch { s = null; }
            if (s == null) s = new AppSettings();
            s.EnsureDefaults();
            return s;
        }

        public void Save()
        {
            try
            {
                var opt = new JsonSerializerOptions { WriteIndented = true };
                File.WriteAllText(Paths.SettingsFile, JsonSerializer.Serialize(this, opt), Encoding.UTF8);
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

        public void EnsureDefaults()
        {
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
