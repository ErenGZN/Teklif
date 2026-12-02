using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace TeklifApp.Core
{
    /// <summary>Teklif sayfasının tüm içeriği. Çizim motoru, PDF ve Excel hep bu modeli kullanır (canlı veya kayıtlı teklif).</summary>
    public class SheetLine
    {
        public string Kod { get; set; } = "";
        public string Tanim { get; set; } = "";
        public string Aciklama { get; set; } = "";
        public string Kategori { get; set; } = "";
        public string GrupAdi { get; set; } = "";      // seçilen fiyat grubu (Suni Deri...)
        public string Material { get; set; } = "";     // manuel
        public string ProductGroup { get; set; } = ""; // manuel
        public double Qty { get; set; } = 1;
        public double Discount { get; set; }
        public double List { get; set; }
        public double Unit { get; set; }
        public double Total { get; set; }
        public double Mat { get; set; }
        public double Isc { get; set; }
        public double Nihai { get; set; }
        public double Kar { get; set; }
    }

    public class SheetModel
    {
        public string Cur { get; set; } = "TL";
        public double Rate { get; set; } = 1;
        public int Decimals { get; set; } = 0;
        public double KdvRate { get; set; } = 0.10;
        public bool NoBorders { get; set; } = false;      // çerçeve çizgileri kaldırılsın mı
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
        public List<CategoryRate> Categories { get; set; } = new List<CategoryRate>();

        public string L(string key) { string v; return Labels.TryGetValue(key, out v) ? v : key; }

        /// <summary>Para birimine göre biçimlendirir (Excel'deki gibi varsayılan 0 ondalık).</summary>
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
                Cur = App.Currency, Rate = Store.Rate(App.Currency), Decimals = s.PriceDecimals, KdvRate = s.Kdv,
                ProjeAdi = o.ProjeAdi, ProjeNo = o.ProjeNo, Musteri = o.Musteri, Yetkili = o.Yetkili,
                MusteriTel = o.MusteriTel, MusteriEposta = o.MusteriEposta, SatisYoneticisi = o.SatisYoneticisi ?? "",
                CompanyText = s.CompanyText, Note = o.NoteFor(App.Currency) ?? s.L("noteText"), Date = DateTime.Today, NoBorders = o.HideBorders,
                Toplam = t.Toplam, Kdv = t.Kdv, Genel = t.Genel, Mat = t.Mat, Isc = t.Isc, Nihai = t.Nihai, Kar = t.Kar
            };
            var p = s.People.FirstOrDefault(x => x.Name == m.SatisYoneticisi);
            m.SatisTel = p?.Phone ?? ""; m.SatisEposta = p?.Email ?? "";
            foreach (var l in s.Labels)
            {
                m.Labels[l.Key] = s.L(l.Key);
                if (!AppSettings.BuiltinLabels.Contains(l.Key) && !string.IsNullOrWhiteSpace(s.L(l.Key))) m.ExtraTexts.Add(s.L(l.Key));
            }
            foreach (var c in s.Categories) m.Categories.Add(new CategoryRate { Key = c.Key, Name = c.Name, Faaliyet = c.Faaliyet, Nakliye = c.Nakliye, Montaj = c.Montaj });
            foreach (var l in lines)
                m.Lines.Add(new SheetLine
                {
                    Kod = l.P.Kod, Tanim = l.P.Tanim, Aciklama = l.P.Aciklama, Kategori = l.CatKey,
                    GrupAdi = l.Group < s.Groups.Count ? s.Groups[l.Group].Title : "",
                    Material = l.S.Material, ProductGroup = l.S.ProductGroup, Qty = l.S.Qty, Discount = l.S.Discount,
                    List = l.List, Unit = l.Unit, Total = l.Total, Mat = l.Mat, Isc = l.Isc, Nihai = l.Nihai, Kar = l.Kar
                });
            return m;
        }
    }

    /// <summary>Kaydedilen teklif: kayıt anındaki fiyat/maliyet/iskonto dahil tüm içerik.</summary>
    public class SavedOffer
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public long Created { get; set; } = DateTime.Now.Ticks;
        public long Updated { get; set; } = DateTime.Now.Ticks;
        public SheetModel Sheet { get; set; } = new SheetModel();
        [System.Text.Json.Serialization.JsonIgnore] public DateTime CreatedAt => new DateTime(Created);
        [System.Text.Json.Serialization.JsonIgnore] public DateTime UpdatedAt => new DateTime(Updated);
    }

    public static class Archive
    {
        public static List<SavedOffer> Items = new List<SavedOffer>();
        static string File_ => Path.Combine(Paths.Root, "offers.json");

        public static void Load()
        {
            try { if (File.Exists(File_)) Items = JsonSerializer.Deserialize<List<SavedOffer>>(File.ReadAllText(File_, Encoding.UTF8)) ?? new List<SavedOffer>(); }
            catch { Items = new List<SavedOffer>(); }
        }

        public static void Save()
        {
            try { File.WriteAllText(File_, JsonSerializer.Serialize(Items), Encoding.UTF8); } catch { }
        }

        /// <summary>Canlı teklifi kaydeder. id verilirse mevcut kaydın üzerine yazar.</summary>
        public static SavedOffer SaveLive(string existingId)
        {
            var model = SheetModel.FromLive();
            SavedOffer so = existingId == null ? null : Items.FirstOrDefault(x => x.Id == existingId);
            if (so == null) { so = new SavedOffer(); Items.Add(so); }
            so.Sheet = model; so.Updated = DateTime.Now.Ticks;
            Save();
            return so;
        }

        public static void Delete(string id) { Items.RemoveAll(x => x.Id == id); Save(); }

        /// <summary>Kayıtlı teklifi Teklif sekmesine yükler (düzenleme için). Fiyatlar güncel verilerle yeniden hesaplanır.</summary>
        public static void LoadIntoLive(SavedOffer so)
        {
            var m = so.Sheet; var o = App.Offer; var s = App.Settings;
            o.ProjeAdi = m.ProjeAdi; o.ProjeNo = m.ProjeNo; o.Musteri = m.Musteri; o.Yetkili = m.Yetkili;
            o.MusteriTel = m.MusteriTel; o.MusteriEposta = m.MusteriEposta; o.SatisYoneticisi = m.SatisYoneticisi;
            o.Notes.Clear(); o.Notes[m.Cur] = m.Note; o.HideBorders = m.NoBorders;
            o.EditingId = so.Id;
            o.Lines.Clear();
            foreach (var l in m.Lines)
            {
                int g = s.Groups.FindIndex(x => x.Title == l.GrupAdi);
                o.Lines[l.Kod] = new LineState { Selected = true, Group = g < 0 ? 0 : g, Qty = l.Qty, Material = l.Material, ProductGroup = l.ProductGroup, Discount = l.Discount };
            }
            s.Currency = m.Cur;
            App.SaveSettings(); App.SaveOffer();
            App.Raise("currency"); App.Raise("offer"); App.Raise("settings");
        }
    }
}
