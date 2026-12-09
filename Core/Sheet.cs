using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace TeklifApp.Core
{
    /// <summary>Teklif satırı (ekran, PDF, Excel ve kayıtlı teklifler bu modeli kullanır).</summary>
    public class SheetLine
    {
        public string Kod { get; set; } = "";
        public string Kod2 { get; set; } = "";              // Online: görünen kod
        public string Renk { get; set; } = "";
        public string Tanim { get; set; } = "";
        public string Aciklama { get; set; } = "";
        public string Kategori { get; set; } = "";
        public string GrupAdi { get; set; } = "";
        public int GrupIdx { get; set; }
        public string Material { get; set; } = "";
        public string ProductGroup { get; set; } = "";
        public double Qty { get; set; } = 1;
        public double Discount { get; set; }                // SSH'ta bayi iskontosu
        public double List { get; set; }
        public double Unit { get; set; }
        public double Total { get; set; }
        public double Mat { get; set; }
        public double Isc { get; set; }
        public double Nihai { get; set; }
        public double Kar { get; set; }
        public double KdvUnit { get; set; }                 // Online
        public double UnitInc { get; set; }                 // Online: birim KDV dahil
        public double Ham { get; set; }                     // SSH
        public double Yon { get; set; }
        public double Nak { get; set; }
        public double Mon { get; set; }
        public double KarRate { get; set; }
        public double BayiAlis { get; set; }
        public double NetKar { get; set; }
        public string CustomId { get; set; } = "";            // dolu ise özel üründür
        public string ImagePath { get; set; } = "";          // özel ürün görseli
        public CustomItem Custom { get; set; } = null;        // özel ürünün girdileri (kayıtlı tekliften düzenleme için)
        [System.Text.Json.Serialization.JsonIgnore] public string Disp => string.IsNullOrEmpty(Kod2) ? Kod : Kod2;
    }

    public class SheetModel
    {
        public string Form { get; set; } = "Kurumsal";
        public string Cur { get; set; } = "TL";
        public double Rate { get; set; } = 1;
        public int Decimals { get; set; } = 0;
        public double KdvRate { get; set; } = 0.10;
        public bool NoBorders { get; set; } = false;
        public string ProjeAdi { get; set; } = "";
        public string ProjeNo { get; set; } = "";
        public string Musteri { get; set; } = "";
        public string Yetkili { get; set; } = "";
        public string MusteriTel { get; set; } = "";
        public string MusteriEposta { get; set; } = "";
        public string SatisYoneticisi { get; set; } = "";
        public string SatisTel { get; set; } = "";
        public string SatisEposta { get; set; } = "";
        public string CompanyText { get; set; } = "";
        public string Note { get; set; } = "";
        public string Report { get; set; } = "";
        public string FormCode { get; set; } = "";
        public List<string> ExtraTexts { get; set; } = new List<string>();
        public DateTime Date { get; set; } = DateTime.Today;
        public Dictionary<string, string> Labels { get; set; } = new Dictionary<string, string>();
        public List<SheetLine> Lines { get; set; } = new List<SheetLine>();
        public double Toplam { get; set; }
        public double Kdv { get; set; }
        public double Genel { get; set; }
        public double Mat { get; set; }
        public double Isc { get; set; }
        public double Nihai { get; set; }
        public double Kar { get; set; }
        public double AvgDisc { get; set; }
        public double IskontoOran { get; set; }             // SSH
        public double IskontoTutar { get; set; }
        public double AltToplam { get; set; }
        public double Yonetim { get; set; }                 // SSH oranları
        public double NakliyeOran { get; set; }
        public double MontajOran { get; set; }
        public double Faaliyet { get; set; }                // Online
        public List<KarRange> Ranges { get; set; } = new List<KarRange>();
        public List<CategoryRate> Categories { get; set; } = new List<CategoryRate>();

        public string L(string key) { string v; return Labels.TryGetValue(key, out v) ? v : key; }

        public string Money(double v)
        {
            string f = "N" + Decimals;
            if (Cur == "TL") return "₺" + v.ToString(f, U.TR);
            return (Cur == "USD" ? "$" : "€") + v.ToString(f, U.EN);
        }

        public static SheetModel FromLive()
        {
            var s = App.Settings; var o = App.Offer;
            OfferTotals t; var lines = OfferCalc.Lines(out t);
            var m = new SheetModel
            {
                Form = App.Form, Cur = App.Currency, Rate = Store.Rate(App.Currency), Decimals = s.PriceDecimals, KdvRate = s.Kdv,
                ProjeAdi = o.ProjeAdi, ProjeNo = o.ProjeNo, Musteri = o.Musteri, Yetkili = o.Yetkili,
                MusteriTel = o.MusteriTel, MusteriEposta = o.MusteriEposta, SatisYoneticisi = o.SatisYoneticisi ?? "",
                CompanyText = s.CompanyText, Note = o.NoteFor(App.Currency) ?? s.L("noteText"), Date = DateTime.Today, NoBorders = o.HideBorders,
                Report = o.Report ?? "", FormCode = s.FormCode,
                Toplam = t.Toplam, Kdv = t.Kdv, Genel = t.Genel, Mat = t.Mat, Isc = t.Isc, Nihai = t.Nihai, Kar = t.Kar, AvgDisc = t.AvgDisc,
                IskontoOran = o.SshDiscount, IskontoTutar = t.Iskonto, AltToplam = t.AltToplam,
                Yonetim = s.Faaliyet, NakliyeOran = s.Nakliye, MontajOran = s.Montaj, Faaliyet = s.Faaliyet
            };
            var p = s.People.FirstOrDefault(x => x.Name == m.SatisYoneticisi);
            m.SatisTel = p?.Phone ?? ""; m.SatisEposta = p?.Email ?? "";
            foreach (var l in s.Labels)
            {
                m.Labels[l.Key] = s.L(l.Key);
                if (!AppSettings.BuiltinLabels.Contains(l.Key) && !string.IsNullOrWhiteSpace(s.L(l.Key))) m.ExtraTexts.Add(s.L(l.Key));
            }
            foreach (var c in s.Categories) m.Categories.Add(new CategoryRate { Key = c.Key, Name = c.Name, Faaliyet = c.Faaliyet, Nakliye = c.Nakliye, Montaj = c.Montaj });
            foreach (var r in s.Ranges) m.Ranges.Add(new KarRange { Lo = r.Lo, Hi = r.Hi, Rate = r.Rate });
            foreach (var l in lines)
            {
                var sl = new SheetLine
                {
                    Kod = l.P.Kod, Kod2 = l.P.Kod2, Renk = l.P.RenkC(App.Currency), Tanim = l.P.TanimC(App.Currency), Aciklama = l.P.AciklamaC(App.Currency), Kategori = l.CatKey,
                    GrupAdi = App.IsKurumsal && l.Group < s.Groups.Count ? s.Groups[l.Group].Title : "", GrupIdx = l.Group,
                    Material = l.D.Material, ProductGroup = l.D.ProductGroup, Qty = l.D.Qty, Discount = l.D.Discount,
                    List = l.List, Unit = l.Unit, Total = l.Total, Mat = l.Mat, Isc = l.Isc, Nihai = l.Nihai, Kar = l.Kar,
                    KdvUnit = l.KdvUnit, UnitInc = l.UnitInc, Ham = l.Ham, Yon = l.Yon, Nak = l.Nak, Mon = l.Mon,
                    KarRate = l.KarRate, BayiAlis = l.BayiAlis, NetKar = l.NetKar
                };
                if (l.Custom != null) { sl.CustomId = l.Custom.Id; sl.ImagePath = l.Custom.ImagePath; sl.Custom = l.Custom.Clone(); sl.GrupAdi = ""; sl.GrupIdx = 0; }
                m.Lines.Add(sl);
            }
            return m;
        }
    }

    public class SavedOffer
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public long Created { get; set; } = DateTime.Now.Ticks;
        public long Updated { get; set; } = DateTime.Now.Ticks;
        public SheetModel Sheet { get; set; } = new SheetModel();
        public string Status { get; set; } = "";            // teklif durumu (Onaylandı, Beklemede...)
        [System.Text.Json.Serialization.JsonIgnore] public DateTime CreatedAt => new DateTime(Created);
        [System.Text.Json.Serialization.JsonIgnore] public DateTime UpdatedAt => new DateTime(Updated);
    }

    /// <summary>
    /// Tekliflerim: her formun kayıtlı teklifleri paylaşılan klasördeki offers.json'da tutulur. Birden fazla bilgisayar aynı anda
    /// kullanırken her değişiklik dosya kilidi altında, güncel dosya okunarak ve sadece ilgili teklif değiştirilerek yazılır;
    /// böylece birinin kaydı diğerinin kaydını ezmez.
    /// </summary>
    public static class Archive
    {
        public static List<SavedOffer> Items = new List<SavedOffer>();
        static DateTime stamp;
        static string File_ => Path.Combine(Paths.Dir, "offers.json");

        static DateTime Stamp() { try { return File.GetLastWriteTimeUtc(File_); } catch { return DateTime.MinValue; } }

        static List<SavedOffer> ReadFile()
        {
            if (!File.Exists(File_)) return new List<SavedOffer>();
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    using (var fs = new FileStream(File_, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var sr = new StreamReader(fs, Encoding.UTF8))
                        return JsonSerializer.Deserialize<List<SavedOffer>>(sr.ReadToEnd()) ?? new List<SavedOffer>();
                }
                catch { System.Threading.Thread.Sleep(200); }
            }
            return null;     // okunamadı: mevcut liste korunur
        }

        public static void Load()
        {
            var l = ReadFile();
            Items = l ?? new List<SavedOffer>();
            stamp = Stamp();
        }

        /// <summary>Başka bir bilgisayar teklif eklediyse/sildiyse/güncellediyse listeyi yeniler. Değiştiyse true.</summary>
        public static bool RefreshIfChanged()
        {
            var t = Stamp();
            if (t == stamp) return false;
            var l = ReadFile();
            if (l == null) return false;
            Items = l; stamp = t;
            return true;
        }

        static void Mutate(Action<List<SavedOffer>> act)
        {
            using (FileLock.Acquire(File_ + ".lock", 10000))
            {
                var list = ReadFile() ?? Items;          // her zaman diskteki en güncel liste üzerinde çalışılır
                act(list);
                string tmp = File_ + "." + Environment.MachineName + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(list), Encoding.UTF8);
                File.Move(tmp, File_, true);
                Items = list; stamp = Stamp();
            }
        }

        public static SavedOffer SaveLive(string existingId)
        {
            var model = SheetModel.FromLive();
            string id = null;
            Mutate(list =>
            {
                SavedOffer so = existingId == null ? null : list.FirstOrDefault(x => x.Id == existingId);
                if (so == null) { so = new SavedOffer(); list.Add(so); }
                so.Sheet = model; so.Updated = DateTime.Now.Ticks; id = so.Id;
            });
            return Items.First(x => x.Id == id);
        }

        public static void Delete(string id) { Mutate(list => list.RemoveAll(x => x.Id == id)); }

        public static void SetStatus(string id, string status)
        {
            Mutate(list =>
            {
                var so = list.FirstOrDefault(x => x.Id == id);
                if (so != null) { so.Status = status ?? ""; so.Updated = DateTime.Now.Ticks; }
            });
        }

        /// <summary>Kayıtlı teklifi Teklif sekmesine yükler. Fiyatlar güncel verilerle yeniden hesaplanır.</summary>
        public static void LoadIntoLive(SavedOffer so)
        {
            var m = so.Sheet; var o = App.Offer; var s = App.Settings;
            o.ProjeAdi = m.ProjeAdi; o.ProjeNo = m.ProjeNo; o.Musteri = m.Musteri; o.Yetkili = m.Yetkili;
            o.MusteriTel = m.MusteriTel; o.MusteriEposta = m.MusteriEposta; o.SatisYoneticisi = m.SatisYoneticisi;
            o.Notes.Clear(); o.Notes[m.Cur] = m.Note; o.HideBorders = m.NoBorders;
            o.Report = m.Report ?? ""; o.SshDiscount = m.IskontoOran;
            o.EditingId = so.Id;
            o.Lines.Clear(); o.Custom.Clear();
            foreach (var l in m.Lines)
            {
                if (l.Custom != null) { o.Custom.Add(l.Custom.Clone()); continue; }      // özel ürünler
                int g = App.IsKurumsal ? (l.GrupIdx > 0 ? l.GrupIdx : Math.Max(0, s.Groups.FindIndex(x => x.Title == l.GrupAdi))) : 0;
                LineState st;
                if (!o.Lines.TryGetValue(l.Kod, out st)) { st = new LineState { Selected = true }; o.Lines[l.Kod] = st; }
                if (!st.Groups.Contains(g)) st.Groups.Add(g);
                st.Groups.Sort(); st.Group = st.Groups[0];
                st.Data[g.ToString()] = new LineData { Qty = l.Qty, Material = l.Material, ProductGroup = l.ProductGroup, Discount = l.Discount };
            }
            s.Currency = m.Cur;
            App.SaveSettings(); App.SaveOffer();
            App.Raise("currency"); App.Raise("offer"); App.Raise("settings");
        }
    }
}
