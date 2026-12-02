using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace TeklifApp.Core
{
    public class LineState
    {
        public bool Selected { get; set; }
        public int Group { get; set; }              // seçili fiyat grubu (0 = Suni Deri / varsayılan "Tip-1")
        public double Qty { get; set; } = 1;
        public string Material { get; set; } = "";  // manuel
        public string ProductGroup { get; set; } = ""; // manuel
        public double Discount { get; set; }        // 0.5 = %50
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
        public string NoteOverride { get; set; } = null;     // ESKİ alan: sadece eski kayıtları okumak için (yüklemede Notes'a taşınır)
        /// <summary>Kullanıcının elle değiştirdiği Not metni — her para birimi (TL/USD/EUR) için ayrı tutulur.
        /// Kayıt yoksa Ayarlar > Teklif Metinleri'ndeki ilgili kurun metni kullanılır.</summary>
        public Dictionary<string, string> Notes { get; set; } = new Dictionary<string, string>();
        public bool HideBorders { get; set; } = false;       // Teklif'te çerçeve çizgilerini kaldır
        public string LastPageText { get; set; } = null;
        public string EditingId { get; set; } = null;     // Tekliflerim'den düzenlemeye alınan kayıt
        public Dictionary<string, LineState> Lines { get; set; } = new Dictionary<string, LineState>();

        public LineState Line(string kod)
        {
            LineState l;
            if (!Lines.TryGetValue(kod, out l)) { l = new LineState(); Lines[kod] = l; }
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
                        // eski sürümde tek bir "NoteOverride" vardı ve hep TL gibi kalıyordu: varsayılan metinse yok say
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

    /// <summary>Uygulama genel durumu + değişiklik bildirimleri.</summary>
    public static class App
    {
        public static AppSettings Settings;
        public static OfferState Offer;
        /// <summary>Ayarlar şifresi girildi mi? (Sütun Ayarları butonları ve gizli sekmeler buna bağlıdır)</summary>
        public static bool Unlocked;

        /// <summary>
        /// Değişiklik nedenleri: "data:Tablo", "offer", "currency", "rates", "settings", "theme", "labels"
        /// </summary>
        public static event Action<string> Changed;
        static SynchronizationContext ui;

        public static void Init()
        {
            Settings = AppSettings.Load();
            Offer = OfferState.Load();
            Store.Load();
            Archive.Load();
            if (Store.Urunler.Count > 0) { Store.RebuildKategori(); }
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
        public int Group;
        public double List, Unit, Total, Mat, Isc, Nihai, Kar;
        public string CatKey;
    }

    public class OfferTotals
    {
        public double Toplam, Kdv, Genel, Mat, Isc, Nihai, Kar;
    }

    public static class OfferCalc
    {
        public static CategoryRate RateFor(string catKey)
        {
            return App.Settings.Categories.FirstOrDefault(c => string.Equals(c.Key, catKey, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Kategori oranlarıyla nihai maliyet: (Malzeme+İşçilik) x (1 + faaliyet + nakliye + montaj)</summary>
        public static double Nihai(double mal, double isc, string catKey)
        {
            var r = RateFor(catKey);
            double k = r == null ? 0 : r.Total;
            return (mal + isc) * (1 + k);
        }

        public static List<OfferLine> Lines(out OfferTotals tot)
        {
            var list = new List<OfferLine>();
            string cur = App.Currency;
            double rate = Store.Rate(cur);

            var selected = new List<KeyValuePair<int, string>>();
            foreach (var kv in App.Offer.Lines)
                if (kv.Value.Selected)
                {
                    int idx = Store.UrunIndexOf(kv.Key);
                    if (idx >= 0) selected.Add(new KeyValuePair<int, string>(idx, kv.Key));
                }
            selected.Sort((a, b) => a.Key.CompareTo(b.Key));   // Ürünler sekmesindeki sıra

            tot = new OfferTotals();
            foreach (var s in selected)
            {
                var p = Store.Urunler[s.Key];
                var st = App.Offer.Lines[s.Value];
                int g = st.Group >= 0 && st.Group < App.Settings.Groups.Count ? st.Group : 0;
                var ci = Calc.Product(p, g, cur, rate);

                var ol = new OfferLine { P = p, S = st, Group = g, CatKey = p.Kategori };
                ol.List = ci.Price;
                ol.Unit = ol.List * (1 - st.Discount);
                ol.Total = ol.Unit * st.Qty;
                ol.Mat = (ci.Mal ?? 0) * st.Qty;
                ol.Isc = (ci.Isc ?? 0) * st.Qty;
                ol.Nihai = Nihai(ol.Mat, ol.Isc, p.Kategori);
                ol.Kar = ol.Nihai == 0 ? 0 : ol.Total / ol.Nihai - 1;
                list.Add(ol);

                tot.Toplam += ol.Total;
                tot.Mat += ol.Mat;
                tot.Isc += ol.Isc;
                tot.Nihai += ol.Nihai;
            }
            tot.Kdv = tot.Toplam * App.Settings.Kdv;
            tot.Genel = tot.Toplam + tot.Kdv;
            tot.Kar = tot.Nihai == 0 ? 0 : tot.Toplam / tot.Nihai - 1;
            return list;
        }
    }
}
