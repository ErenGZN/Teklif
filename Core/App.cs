using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace TeklifApp.Core
{
    /// <summary>Teklif satırının (ürün + fiyat grubu) kullanıcı girdileri.</summary>
    public class LineData
    {
        public double Qty { get; set; } = 1;
        public string Material { get; set; } = "";      // manuel
        public string ProductGroup { get; set; } = "";  // manuel
        public double Discount { get; set; }            // Kurumsal/Online: iskonto, SSH: bayi iskontosu
    }

    /// <summary>
    /// Bir ürünün teklifteki durumu. Kurumsal formda aynı ürün birden fazla fiyat grubuyla (örn. Kumaş Tip-1 ve Doğal Deri)
    /// ayrı satırlar olarak eklenebilir: Groups listesindeki her grup bir satır olur, her satırın verisi Data'da tutulur.
    /// </summary>
    public class LineState : LineData
    {
        public bool Selected { get; set; }
        public int Group { get; set; }                              // eski kayıtlar için (tek grup)
        public List<int> Groups { get; set; } = new List<int>();    // seçili fiyat grupları (boşsa Group/varsayılan)
        public Dictionary<string, LineData> Data { get; set; } = new Dictionary<string, LineData>();

        public List<int> EffGroups() { return Groups.Count > 0 ? Groups.ToList() : new List<int> { Group }; }

        public LineData Get(int g)
        {
            LineData d;
            string k = g.ToString();
            if (!Data.TryGetValue(k, out d))
            {
                d = Data.Count == 0
                    ? new LineData { Qty = Qty, Material = Material, ProductGroup = ProductGroup, Discount = Discount }   // eski tek satırlı kayıt
                    : new LineData { Qty = 1, Discount = App.IsSsh ? 0.15 : 0 };
                Data[k] = d;
            }
            return d;
        }

        /// <summary>Gruba tıklama: işaretlenirse o grup için ayrı satır eklenir, işaret kalkarsa satır çıkar.</summary>
        public void ToggleGroup(int g, bool on)
        {
            if (Groups.Count == 0)
            {   // henüz açık seçim yok: varsayılan grup işaretli görünür
                if (on) { Groups = new List<int> { g }; Group = g; }
                return;
            }
            if (on) { if (!Groups.Contains(g)) Groups.Add(g); }
            else Groups.Remove(g);
            if (Groups.Count == 0) Group = 0; else { Groups.Sort(); Group = Groups[0]; }
        }
    }

    /// <summary>
    /// Özel ürün: Ürünler listesinde olmayan, teklife elle eklenen ürün. Tüm alanlar manuel girilir; Ürünler'e kaydedilmez.
    /// Girilen fiyat/maliyet değerleri Cur para birimindedir; teklifteki kura göre otomatik çevrilir.
    /// </summary>
    public class CustomItem : LineData
    {
        public const string Prefix = "ÖZEL-";
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 6);
        public string Kod2 { get; set; } = "";          // kullanıcının yazdığı ürün kodu
        public string Tanim { get; set; } = "";
        public string Aciklama { get; set; } = "";
        public string Renk { get; set; } = "";          // Online
        public string Kategori { get; set; } = "";      // Kurumsal: oranlar için kategori anahtarı (örn. 01-Koltuk)
        public string ImagePath { get; set; } = "";
        public string Cur { get; set; } = "TL";
        public double Price { get; set; }               // Kurumsal: liste fiyatı (KDV hariç) | Online: satış fiyatı (KDV dahil) | SSH: birim fiyat (0 = otomatik hesapla)
        public double Mal { get; set; }                 // birim malzeme maliyeti
        public double Isc { get; set; }                 // birim işçilik maliyeti
        [System.Text.Json.Serialization.JsonIgnore] public string Key => Prefix + Id;
        public CustomItem Clone() { return (CustomItem)MemberwiseClone(); }
    }

    public class OfferState
    {
        public string ProjeAdi { get; set; } = "";
        public string ProjeNo { get; set; } = "";
        public string Musteri { get; set; } = "";
        public string Yetkili { get; set; } = "";
        public string MusteriTel { get; set; } = "";
        public string MusteriEposta { get; set; } = "";
        public string SatisYoneticisi { get; set; } = "";
        public string NoteOverride { get; set; } = null;     // ESKİ alan (yüklemede Notes'a taşınır)
        public Dictionary<string, string> Notes { get; set; } = new Dictionary<string, string>();
        public bool HideBorders { get; set; } = false;
        public double BulkDiscount { get; set; } = 0;        // son girilen toplu iskonto oranı (0.1 = %10)
        public string LastPageText { get; set; } = null;
        public string EditingId { get; set; } = null;
        public string Report { get; set; } = "";             // SSH: teknik servis raporu metni
        public double SshDiscount { get; set; } = 0;         // SSH: toplam iskonto oranı (F29)
        public Dictionary<string, LineState> Lines { get; set; } = new Dictionary<string, LineState>();
        public List<CustomItem> Custom { get; set; } = new List<CustomItem>();    // özel ürünler (teklife özel)
        public LineState Line(string kod)
        {
            LineState l;
            if (!Lines.TryGetValue(kod, out l)) { l = new LineState { Discount = App.IsSsh ? 0.15 : 0 }; Lines[kod] = l; }
            return l;
        }

        public string NoteFor(string cur) { string v; return Notes != null && Notes.TryGetValue(cur, out v) ? v : null; }

        public static OfferState Load()
        {
            try
            {
                if (File.Exists(Paths.OfferFile))
                {
                    var o = JsonSerializer.Deserialize<OfferState>(File.ReadAllText(Paths.OfferFile, Encoding.UTF8));
                    if (o != null)
                    {
                        if (o.Notes == null) o.Notes = new Dictionary<string, string>();
                        if (o.NoteOverride != null)
                        {
                            var def = App.Settings?.Labels.FirstOrDefault(x => x.Key == "noteText");
                            if (def == null || (o.NoteOverride.Trim() != def.TL.Trim() && o.NoteOverride.Trim() != def.USD.Trim() && o.NoteOverride.Trim() != def.EUR.Trim()))
                                if (!o.Notes.ContainsKey("TL")) o.Notes["TL"] = o.NoteOverride;
                            o.NoteOverride = null;
                        }
                        return o;
                    }
                }
            }
            catch { }
            return new OfferState();
        }

        public void Save()
        {
            try { File.WriteAllText(Paths.OfferFile, JsonSerializer.Serialize(this), Encoding.UTF8); }
            catch { }
        }
    }

    public class GlobalSettings
    {
        public string ActiveForm { get; set; } = "Kurumsal";
        public string AppName { get; set; } = "";
        /// <summary>Sabit: Windows ekranı ölçeklendirir, tasarım hiçbir ekranda kaymaz (varsayılan). Net: yüksek DPI'da keskin (deneysel).</summary>
        public string DpiMode { get; set; } = "Sabit";
    }

    /// <summary>Uygulama genel durumu + değişiklik bildirimleri + aktif form (Kurumsal / Online / SSH).</summary>
    public static class App
    {
        public static AppSettings Settings;
        public static OfferState Offer;
        public static GlobalSettings Global = new GlobalSettings();
        public static bool Unlocked;

        public static event Action<string> Changed;
        static SynchronizationContext ui;

        public static string Form => Paths.Profile;
        public static bool IsKurumsal => Paths.Profile == "Kurumsal";
        public static bool IsOnline => Paths.Profile == "Online";
        public static bool IsSsh => Paths.Profile == "SSH";
        public static readonly string[] Forms = { "Kurumsal", "Online", "SSH" };

        public static string FormTitle(string form)
        {
            string n = string.IsNullOrWhiteSpace(Global.AppName) ? "Teklif" : Global.AppName.Trim();
            return n + (form == "Kurumsal" ? " Kurumsal Satış Formu" : form == "Online" ? " Online Satış Formu" : " SSH Formu");
        }

        /// <summary>Bu bilgisayara özel genel tercihler (son kullanılan form, ekran ölçekleme).</summary>
        class LocalGlobal
        {
            public string ActiveForm { get; set; } = "Kurumsal";
            public string DpiMode { get; set; } = "Sabit";
        }

        /// <summary>Paylaşılan settings.json'ın son değişiklik zamanı: başka bilgisayar ayarı değiştirirse fark edilir.</summary>
        public static DateTime SettingsStamp;

        static void LoadGlobal()
        {
            Global = new GlobalSettings();
            try { if (File.Exists(Paths.GlobalFile)) Global = JsonSerializer.Deserialize<GlobalSettings>(File.ReadAllText(Paths.GlobalFile, Encoding.UTF8)) ?? new GlobalSettings(); }
            catch { Global = new GlobalSettings(); }
            try
            {
                if (File.Exists(Paths.LocalFile))
                {
                    var l = JsonSerializer.Deserialize<LocalGlobal>(File.ReadAllText(Paths.LocalFile, Encoding.UTF8));
                    if (l != null) { Global.ActiveForm = l.ActiveForm; Global.DpiMode = l.DpiMode; }
                }
            }
            catch { }
            if (Array.IndexOf(Forms, Global.ActiveForm) < 0) Global.ActiveForm = "Kurumsal";
        }

        public static void SaveGlobal()
        {
            try { File.WriteAllText(Paths.LocalFile, JsonSerializer.Serialize(new LocalGlobal { ActiveForm = Global.ActiveForm, DpiMode = Global.DpiMode }), Encoding.UTF8); } catch { }
            try { File.WriteAllText(Paths.GlobalFile, JsonSerializer.Serialize(new GlobalSettings { AppName = Global.AppName }), Encoding.UTF8); } catch { }
        }

        /// <summary>
        /// Ağdaki başka bir bilgisayar ayarları veya kayıtlı teklifleri değiştirdiyse bu bilgisayara yansıtır (MainForm zamanlayıcısı çağırır).
        /// Para birimi ve tema gibi kullanıcıya özel tercihler korunur.
        /// </summary>
        public static void CheckExternal()
        {
            try
            {
                var t = File.GetLastWriteTimeUtc(Paths.SettingsFile);
                if (t != SettingsStamp)
                {
                    SettingsStamp = t;
                    var n = AppSettings.Load(Form);
                    n.AppName = Global.AppName;
                    Settings = n;
                    Raise("settings");
                }
                if (Archive.RefreshIfChanged()) Raise("archive");
            }
            catch { }
        }

        static void LoadProfile(string form)
        {
            Paths.Use(form);
            Settings = AppSettings.Load(form);
            if (string.IsNullOrWhiteSpace(Global.AppName)) { Global.AppName = Settings.AppName; SaveGlobal(); }   // ilk açılış: mevcut ad korunur
            Settings.AppName = Global.AppName;
            try { SettingsStamp = File.GetLastWriteTimeUtc(Paths.SettingsFile); } catch { }
            Offer = OfferState.Load();
            Store.Load();
            Archive.Load();
            if (IsKurumsal && Store.Urunler.Count > 0) Store.RebuildKategori();
        }

        /// <summary>formOverride: arka plan görevi (--form) için.</summary>
        public static void Init(string formOverride = null)
        {
            LoadGlobal();
            string f = formOverride ?? Global.ActiveForm;
            if (Array.IndexOf(Forms, f) < 0) f = "Kurumsal";
            Global.ActiveForm = f;
            LoadProfile(f);
        }

        /// <summary>Formu değiştirir: mevcut ayarları kaydeder, seçilen formun ayar/veri/teklif klasörünü yükler.</summary>
        public static void SwitchForm(string form)
        {
            if (form == Form) return;
            try { Settings.Save(); Offer.Save(); } catch { }
            Global.ActiveForm = form; SaveGlobal();
            ImageService.ClearMemory();
            TeklifApp.UI.SheetRenderer.ClearImageCache();
            LoadProfile(form);
            Raise("form");
        }

        public static void CaptureUi() { ui = SynchronizationContext.Current; }

        public static void Raise(string why)
        {
            var h = Changed;
            if (h == null) return;
            if (ui != null && SynchronizationContext.Current != ui) ui.Post(_ => h(why), null);
            else h(why);
        }

        public static void SaveSettings() { Settings.Save(); }
        public static void SaveOffer() { Offer.Save(); }
        public static string Currency => Settings.Currency;
    }

    // ---------------------------- Teklif hesabı ----------------------------
    public class OfferLine
    {
        public UrunRow P;
        public LineState S;
        public LineData D;
        public int Group;
        public double List, Unit, Total, Mat, Isc, Nihai, Kar;
        public double KdvUnit, UnitInc, Ham, Yon, Nak, Mon, KarRate, BayiAlis, NetKar;
        public string CatKey;
        public CustomItem Custom;
    }

    public class OfferTotals
    {
        public double Toplam, Kdv, Genel, Mat, Isc, Nihai, Kar, Iskonto, AltToplam, AvgDisc;
    }

    public static class OfferCalc
    {
        public static CategoryRate RateFor(string catKey)
        {
            return App.Settings.Categories.FirstOrDefault(c => string.Equals(c.Key, catKey, StringComparison.OrdinalIgnoreCase));
        }

        public static double Nihai(double mal, double isc, string catKey)
        {
            var r = RateFor(catKey);
            double k = r == null ? 0 : r.Total;
            return (mal + isc) * (1 + k);
        }

        /// <summary>SSH kar oranı: ham maliyetin (TL) düştüğü aralığa göre.</summary>
        public static double KarFor(double hamTl)
        {
            var rs = App.Settings.Ranges.OrderBy(r => r.Lo).ToList();
            double rate = 0;
            foreach (var r in rs) if (hamTl >= r.Lo && (r.Hi <= 0 || hamTl < r.Hi)) rate = r.Rate;
            return rate;
        }

        public static List<OfferLine> Lines(out OfferTotals tot)
        {
            var list = new List<OfferLine>();
            var s = App.Settings;
            string cur = App.Currency;
            double rate = Store.Rate(cur);

            var selected = new List<KeyValuePair<int, string>>();
            foreach (var kv in App.Offer.Lines)
                if (kv.Value.Selected)
                {
                    int idx = Store.UrunIndexOf(kv.Key);
                    if (idx >= 0) selected.Add(new KeyValuePair<int, string>(idx, kv.Key));
                }
            selected.Sort((a, b) => a.Key.CompareTo(b.Key));

            tot = new OfferTotals();
            int discN = 0;
            foreach (var sel in selected)
            {
                var p = Store.Urunler[sel.Key];
                var st = App.Offer.Lines[sel.Value];
                var groups = App.IsKurumsal ? st.EffGroups() : new List<int> { 0 };
                foreach (int gi in groups)
                {
                    int g = gi >= 0 && gi < Math.Max(1, s.Groups.Count) ? gi : 0;
                    var ol = Build(p, st.Get(g), g, null, cur, rate, s, tot, ref discN);
                    ol.S = st;
                    list.Add(ol);
                }
            }

            // Özel ürünler: ürün listesine kaydedilmez, teklifte ürünlerin altına eklenir (aynı hesap mantığı)
            foreach (var ci in App.Offer.Custom)
            {
                double rc = Store.Rate(ci.Cur);     // girilen değerleri TL'ye çevirir
                var p = new UrunRow
                {
                    Kod = ci.Key, Kod2 = string.IsNullOrWhiteSpace(ci.Kod2) ? "—" : ci.Kod2, Tanim = ci.Tanim, Aciklama = ci.Aciklama, Renk = ci.Renk,
                    Kategori = ci.Kategori ?? "", Fiyat = new double[] { ci.Price * rc }, Mal = ci.Mal * rc, Isc = ci.Isc * rc
                };
                var ol = Build(p, ci, 0, ci, cur, rate, s, tot, ref discN);
                ol.S = new LineState();
                list.Add(ol);
            }

            if (App.IsSsh)
            {   // TUTAR, İSKONTO (düşülür), ALT TOPLAM, KDV (alt toplam üzerinden), GENEL TOPLAM
                tot.Iskonto = tot.Toplam * App.Offer.SshDiscount;
                tot.AltToplam = tot.Toplam - tot.Iskonto;
                tot.Kdv = tot.AltToplam * s.Kdv;
                tot.Genel = tot.AltToplam + tot.Kdv;
                tot.Kar = 0;
            }
            else
            {
                tot.Kdv = tot.Toplam * s.Kdv;
                tot.Genel = tot.Toplam + tot.Kdv;
                tot.AltToplam = tot.Toplam;
                tot.Kar = tot.Nihai == 0 ? 0 : tot.Toplam / tot.Nihai - 1;
                if (App.IsOnline) tot.AvgDisc = discN == 0 ? 0 : tot.AvgDisc / discN;
            }
            return list;
        }

        /// <summary>Bir ürün (veya özel ürün) satırının fiyat/maliyet hesabı. Ürün TL değerleri p içindedir; rate ile seçili kura çevrilir.</summary>
        static OfferLine Build(UrunRow p, LineData d, int g, CustomItem custom, string cur, double rate, AppSettings s, OfferTotals tot, ref int discN)
        {
            var ol = new OfferLine { P = p, D = d, Group = g, CatKey = p.Kategori, Custom = custom };
            if (App.IsKurumsal)
            {
                double price, mal, isc;
                if (custom != null) { price = p.Fiyat[0] / rate; mal = (p.Mal ?? 0) / rate; isc = (p.Isc ?? 0) / rate; }
                else { var ci = Calc.Product(p, g, cur, rate); price = ci.Price; mal = ci.Mal ?? 0; isc = ci.Isc ?? 0; }
                ol.List = price; ol.Unit = ol.List * (1 - d.Discount); ol.Total = ol.Unit * d.Qty;
                ol.Mat = mal * d.Qty; ol.Isc = isc * d.Qty;
                ol.Nihai = Nihai(ol.Mat, ol.Isc, p.Kategori);
                ol.Kar = ol.Nihai == 0 ? 0 : ol.Total / ol.Nihai - 1;
                tot.Toplam += ol.Total;
            }
            else if (App.IsOnline)
            {   // G = liste (KDV hariç) = satış fiyatı / 1,1 ; H = G x (1-iskonto) ; I = H x KDV ; J = H + I ; K = J x adet (KDV dahil)
                ol.List = Calc.ListPrice(p, 0, cur, rate) / 1.1; ol.Unit = ol.List * (1 - d.Discount);
                ol.KdvUnit = ol.Unit * s.Kdv; ol.UnitInc = ol.Unit + ol.KdvUnit; ol.Total = ol.UnitInc * d.Qty;
                ol.Mat = (p.Mal ?? 0) / rate * d.Qty; ol.Isc = (p.Isc ?? 0) / rate * d.Qty;
                ol.Nihai = (ol.Mat + ol.Isc) * (1 + s.Faaliyet + s.Nakliye);
                ol.Kar = ol.Nihai == 0 ? 0 : (ol.Total / (1 + s.Kdv)) / ol.Nihai - 1;
                tot.Toplam += ol.Total / (1 + s.Kdv); discN++; tot.AvgDisc += d.Discount;
            }
            else
            {   // SSH: ham = malzeme + işçilik ; nihai = ham x (1 + yönetim + nakliye + montaj) ; birim fiyat = nihai x (1 + kar)
                double malTl = p.Mal ?? 0, iscTl = p.Isc ?? 0, hamTl = malTl + iscTl;
                ol.Mat = malTl / rate; ol.Isc = iscTl / rate; ol.Ham = ol.Mat + ol.Isc;
                ol.Yon = ol.Ham * s.Faaliyet; ol.Nak = ol.Ham * s.Nakliye; ol.Mon = ol.Ham * s.Montaj;
                ol.Nihai = ol.Ham + ol.Yon + ol.Nak + ol.Mon;
                ol.KarRate = KarFor(hamTl);
                ol.Unit = ol.Nihai * (1 + ol.KarRate);
                if (custom != null && custom.Price > 0) ol.Unit = p.Fiyat[0] / rate;     // özel ürün: elle girilen birim fiyat
                ol.List = ol.Unit;
                ol.Total = ol.Unit * d.Qty;
                ol.BayiAlis = ol.Unit * (1 - d.Discount);
                ol.NetKar = ol.Nihai == 0 ? 0 : ol.BayiAlis / ol.Nihai - 1;
                ol.Kar = ol.NetKar;
                tot.Toplam += ol.Total;
            }
            if (!App.IsSsh) { tot.Mat += ol.Mat; tot.Isc += ol.Isc; tot.Nihai += ol.Nihai; }
            return ol;
        }
    }
}
