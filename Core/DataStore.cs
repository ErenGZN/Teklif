using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace TeklifApp.Core
{
    // ---------------------------- Modeller ----------------------------
    public class MaliyetTable
    {
        public List<string> Kod { get; set; } = new List<string>();
        public List<double> Mal { get; set; } = new List<double>();
        public List<double> Isc { get; set; } = new List<double>();
    }

    public class MaliyetlerTable
    {
        public string[] Headers { get; set; } = new string[0];
        public List<string[]> Rows { get; set; } = new List<string[]>();
        public List<double?> M { get; set; } = new List<double?>();   // Malzeme (Maliyet sekmesinden hesaplanır)
        public List<double?> N { get; set; } = new List<double?>();   // İşçilik
    }

    public class CalismaTable
    {
        public string[] Headers { get; set; } = new string[0];
        public List<string[]> Rows { get; set; } = new List<string[]>();
        // Her satır için grup sayısı x 2 değer: [g*2]=Malzeme, [g*2+1]=İşçilik (TL)
        public List<double?[]> Vals { get; set; } = new List<double?[]>();
    }

    /// <summary>$ veya € fiyat listesindeki metin alanları (boş olanlar ₺ listesinden alınır).</summary>
    public class UrunAlt
    {
        public string Tanim { get; set; } = "";
        public string G { get; set; } = "";
        public string D { get; set; } = "";
        public string Y { get; set; } = "";
        public string Aciklama { get; set; } = "";
        public string Renk { get; set; } = "";
        public string Kategori { get; set; } = "";
    }

    public class UrunRow
    {
        public string Kod { get; set; } = "";
        public string Tanim { get; set; } = "";
        public string G { get; set; } = "";
        public string D { get; set; } = "";
        public string Y { get; set; } = "";
        public string Aciklama { get; set; } = "";
        public double[] Fiyat { get; set; } = new double[4];   // TL liste fiyatları (grup sırasına göre)
        public string Kategori { get; set; } = "";
        public string Kod2 { get; set; } = "";         // Online: görünen ürün kodu (No); boşsa Kod
        public string Renk { get; set; } = "";         // Online: renk
        public double[] FiyatUsd { get; set; }         // isteğe bağlı $ fiyat listesi (grup sırasına göre); yoksa ₺ listesi kurla çevrilir
        public double[] FiyatEur { get; set; }         // isteğe bağlı € fiyat listesi
        public UrunAlt AltUsd { get; set; }            // $ listesindeki tanım / G / D / Y / açıklama
        public UrunAlt AltEur { get; set; }            // € listesindeki alanlar

        UrunAlt AltFor(string cur) { return cur == "USD" ? AltUsd : cur == "EUR" ? AltEur : null; }
        static string Pick(string alt, string tl) { return string.IsNullOrEmpty(alt) ? tl : alt; }
        // Seçili para birimine göre görünecek metinler: o para biriminin listesinde doluysa o, değilse ₺ listesindeki
        public string TanimC(string cur) { var a = AltFor(cur); return a == null ? Tanim : Pick(a.Tanim, Tanim); }
        public string AciklamaC(string cur) { var a = AltFor(cur); return a == null ? Aciklama : Pick(a.Aciklama, Aciklama); }
        public string GC(string cur) { var a = AltFor(cur); return a == null ? G : Pick(a.G, G); }
        public string DC(string cur) { var a = AltFor(cur); return a == null ? D : Pick(a.D, D); }
        public string YC(string cur) { var a = AltFor(cur); return a == null ? Y : Pick(a.Y, Y); }
        public string RenkC(string cur) { var a = AltFor(cur); return a == null ? Renk : Pick(a.Renk, Renk); }
        public string KategoriC(string cur) { var a = AltFor(cur); return a == null ? Kategori : Pick(a.Kategori, Kategori); }
        public double? Mal { get; set; }               // Online/SSH: malzeme maliyeti (TL)
        public double? Isc { get; set; }               // Online/SSH: işçilik maliyeti (TL)
        [System.Text.Json.Serialization.JsonIgnore] public string Disp => string.IsNullOrEmpty(Kod2) ? Kod : Kod2;
    }

    public class KurRow
    {
        public long T { get; set; }
        public double Usd { get; set; }
        public double Eur { get; set; }
        public double Gbp { get; set; }
        public bool Prov { get; set; }       // TCMB verisi bulunamadığı için önceki günden taşındı
        [System.Text.Json.Serialization.JsonIgnore]
        public DateTime Date => new DateTime(T);
    }

    // ---------------------------- Depo ----------------------------
    public static class Store
    {
        public static MaliyetTable Maliyet = new MaliyetTable();
        public static MaliyetlerTable Maliyetler = new MaliyetlerTable();
        public static CalismaTable Calisma = new CalismaTable();
        public static List<UrunRow> Urunler = new List<UrunRow>();
        public static List<KurRow> Kurlar = new List<KurRow>();
        public static Dictionary<string, string> Hashes = new Dictionary<string, string>();

        public static readonly object Lock = new object();
        static Dictionary<string, int> calIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        static Dictionary<string, int> urunIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // ---------------- Kalıcılık ----------------
        static string F(string name) => Path.Combine(Paths.Data, name + ".json.gz");

        static void SaveJson<T>(string name, T obj)
        {
            string tmp = F(name) + "." + Environment.MachineName + ".tmp";
            using (var fs = File.Create(tmp))
            using (var gz = new GZipStream(fs, CompressionLevel.Fastest))
                JsonSerializer.Serialize(gz, obj);
            File.Move(tmp, F(name), true);       // okuyan bilgisayar yarım dosya görmesin diye tek adımda değiştirilir
        }

        static T LoadJson<T>(string name) where T : class
        {
            if (!File.Exists(F(name))) return null;
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    using (var fs = new FileStream(F(name), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var gz = new GZipStream(fs, CompressionMode.Decompress))
                        return JsonSerializer.Deserialize<T>(gz);
                }
                catch { System.Threading.Thread.Sleep(200); }     // başka bilgisayar yazıyor olabilir: kısa bekleyip tekrar dene
            }
            return null;
        }

        public static void Load()
        {
            lock (Lock)
            {
                Maliyet = LoadJson<MaliyetTable>("maliyet") ?? new MaliyetTable();
                Maliyetler = LoadJson<MaliyetlerTable>("maliyetler") ?? new MaliyetlerTable();
                Calisma = LoadJson<CalismaTable>("calisma") ?? new CalismaTable();
                Urunler = LoadJson<List<UrunRow>>("urunler") ?? new List<UrunRow>();
                Kurlar = LoadJson<List<KurRow>>("kurlar") ?? new List<KurRow>();
                Hashes = LoadJson<Dictionary<string, string>>("hashes") ?? new Dictionary<string, string>();
                BuildIndexes();
            }
        }

        public static void Save(string table)
        {
            lock (Lock)
            {
                using (FileLock.Acquire(Path.Combine(Paths.Data, "store.lock"), 15000))     // ağdaki diğer bilgisayarlarla sıralı yazma
                {
                    switch (table)
                    {
                        case "Maliyet": SaveJson("maliyet", Maliyet); break;
                        case "Maliyetler": SaveJson("maliyetler", Maliyetler); break;
                        case "Calisma": SaveJson("calisma", Calisma); break;
                        case "Urunler": SaveJson("urunler", Urunler); break;
                        case "Kurlar": SaveJson("kurlar", Kurlar); break;
                    }
                    SaveJson("hashes", Hashes);
                    File.WriteAllText(Paths.StampFile, DateTime.Now.Ticks.ToString());
                }
            }
        }

        // ---------------- İndeksler ----------------
        public static void BuildIndexes()
        {
            calIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var cfg = App.Settings.Sources.ContainsKey("Calisma") ? App.Settings.Src("Calisma") : new SourceConfig();
            int ik = cfg.Idx("kod");
            if (ik >= 0)
                for (int i = 0; i < Calisma.Rows.Count; i++)
                {
                    string k = Calisma.Rows[i][ik];
                    if (!string.IsNullOrEmpty(k) && !calIdx.ContainsKey(k)) calIdx[k] = i;
                }
            urunIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Urunler.Count; i++)
                if (!string.IsNullOrEmpty(Urunler[i].Kod) && !urunIdx.ContainsKey(Urunler[i].Kod)) urunIdx[Urunler[i].Kod] = i;
        }

        public static int UrunIndexOf(string kod)
        {
            int i;
            return kod != null && urunIdx.TryGetValue(kod, out i) ? i : -1;
        }

        public static int CalIndexOf(string kod)
        {
            int i;
            return kod != null && calIdx.TryGetValue(kod, out i) ? i : -1;
        }

        // ---------------- Yeniden hesaplama zinciri ----------------
        /// <summary>Maliyet → Maliyetler (M,N) → Çalışma (4 grup) → Ürünler (kategori)</summary>
        public static void RebuildMaliyetler()
        {
            var cfg = App.Settings.Src("Maliyetler");
            int iNo = cfg.Idx("no");
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Maliyet.Kod.Count; i++)
                if (!map.ContainsKey(Maliyet.Kod[i])) map[Maliyet.Kod[i]] = i;   // DÜŞEYARA: ilk eşleşme

            var m = new List<double?>(Maliyetler.Rows.Count);
            var n = new List<double?>(Maliyetler.Rows.Count);
            foreach (var row in Maliyetler.Rows)
            {
                int idx;
                string key = iNo >= 0 && iNo < row.Length ? row[iNo] : "";
                if (map.TryGetValue(key, out idx)) { m.Add(Maliyet.Mal[idx]); n.Add(Maliyet.Isc[idx]); }
                else { m.Add(null); n.Add(null); }
            }
            Maliyetler.M = m;
            Maliyetler.N = n;
        }

        class Agg { public double SumM, SumN; public int Cnt; public bool ErrM, ErrN; }

        public static void RebuildCalisma()
        {
            var cfgM = App.Settings.Src("Maliyetler");
            int iK2 = cfgM.Idx("kod2"), iVar = cfgM.Idx("varyant");
            var agg = new Dictionary<string, Agg>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Maliyetler.Rows.Count; i++)
            {
                var row = Maliyetler.Rows[i];
                if (iK2 < 0 || iVar < 0) break;
                string key = row[iK2] + "\u0001" + row[iVar];
                Agg a;
                if (!agg.TryGetValue(key, out a)) { a = new Agg(); agg[key] = a; }
                a.Cnt++;
                double? mv = i < Maliyetler.M.Count ? Maliyetler.M[i] : null;
                double? nv = i < Maliyetler.N.Count ? Maliyetler.N[i] : null;
                // Excel ÇOKEĞERORTALAMA: eşleşen hücrelerden biri hata ise sonuç hata → EĞERHATA("") → boş
                if (mv.HasValue) a.SumM += mv.Value; else a.ErrM = true;
                if (nv.HasValue) a.SumN += nv.Value; else a.ErrN = true;
            }

            var cfgC = App.Settings.Src("Calisma");
            int ik = cfgC.Idx("kod");
            var groups = App.Settings.Groups;
            var vals = new List<double?[]>(Calisma.Rows.Count);
            foreach (var row in Calisma.Rows)
            {
                var v = new double?[groups.Count * 2];
                string code = ik >= 0 && ik < row.Length ? row[ik] : "";
                for (int g = 0; g < groups.Count; g++)
                {
                    Agg a;
                    if (!string.IsNullOrEmpty(code) && agg.TryGetValue(code + "\u0001" + groups[g].Variant, out a) && a.Cnt > 0)
                    {
                        if (!a.ErrM) v[g * 2] = a.SumM / a.Cnt;
                        if (!a.ErrN) v[g * 2 + 1] = a.SumN / a.Cnt;
                    }
                }
                vals.Add(v);
            }
            Calisma.Vals = vals;
            BuildIndexes();
        }

        public static void RebuildKategori()
        {
            var cfg = App.Settings.Src("Maliyetler");
            int iK2 = cfg.Idx("kod2"), iMk = cfg.Idx("mk1");
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (iK2 >= 0 && iMk >= 0)
                foreach (var r in Maliyetler.Rows)
                    if (!string.IsNullOrEmpty(r[iK2]) && !map.ContainsKey(r[iK2])) map[r[iK2]] = r[iMk];
            foreach (var u in Urunler)
            {
                string k;
                u.Kategori = map.TryGetValue(u.Kod, out k) ? k : "";
            }
        }

        /// <summary>Bir tablo güncellendikten sonra bağımlı tabloları yeniden hesaplar.</summary>
        /// <summary>Online form: Ürünler'deki Varyant No ile Maliyet sekmesinden malzeme ve işçilik bulunur (L, M).</summary>
        public static void RebuildOnline()
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Maliyet.Kod.Count; i++) if (!map.ContainsKey(Maliyet.Kod[i])) map[Maliyet.Kod[i]] = i;
            foreach (var u in Urunler)
            {
                int idx;
                if (map.TryGetValue(u.Kod, out idx)) { u.Mal = Maliyet.Mal[idx]; u.Isc = Maliyet.Isc[idx]; }
                else { u.Mal = null; u.Isc = null; }
            }
        }

        public static void RebuildFrom(string table)
        {
            lock (Lock)
            {
                if (App.IsOnline) { if (table == "Maliyet" || table == "Urunler") { RebuildOnline(); BuildIndexes(); } return; }
                if (App.IsSsh) { BuildIndexes(); return; }
                if (table == "Maliyet") { RebuildMaliyetler(); RebuildCalisma(); RebuildKategori(); }
                else if (table == "Maliyetler") { RebuildMaliyetler(); RebuildCalisma(); RebuildKategori(); }
                else if (table == "Calisma") { RebuildCalisma(); }
                else if (table == "Urunler") { RebuildKategori(); BuildIndexes(); }
            }
        }

        // ---------------- Kur ----------------
        public static KurRow LatestKur()
        {
            if (Kurlar.Count == 0) return null;
            DateTime today = DateTime.Today;
            for (int i = Kurlar.Count - 1; i >= 0; i--)
                if (Kurlar[i].Date <= today) return Kurlar[i];
            return Kurlar[Kurlar.Count - 1];
        }

        public static double Rate(string cur)
        {
            if (cur == "TL") return 1;
            var k = LatestKur();
            if (k == null) return 1;
            double r = cur == "USD" ? k.Usd : k.Eur;
            return r > 0 ? r : 1;
        }

        public static KurRow KurOn(DateTime d)
        {
            for (int i = Kurlar.Count - 1; i >= 0; i--)
                if (Kurlar[i].Date <= d.Date) return Kurlar[i];
            return null;
        }
    }

    // ---------------------------- Ürün hesapları ----------------------------
    public struct CostInfo
    {
        public double Price;        // liste fiyatı (seçili kurda)
        public double? Mal;         // malzeme maliyeti
        public double? Isc;         // işçilik maliyeti
        public double? Nihai;       // (Malzeme+İşçilik) x (1+faaliyet+nakliye)
    }

    public static class Calc
    {
        /// <summary>
        /// Seçili para birimindeki liste fiyatı. $ veya € seçiliyse ve o ürün için ayrı $/€ fiyat listesi varsa o fiyat kullanılır;
        /// yoksa ₺ liste fiyatı günlük kurla çevrilir.
        /// </summary>
        public static double ListPrice(UrunRow p, int g, string cur, double rate)
        {
            double[] arr = cur == "USD" ? p.FiyatUsd : cur == "EUR" ? p.FiyatEur : null;
            if (arr != null && g >= 0 && g < arr.Length && arr[g] > 0) return arr[g];
            return g >= 0 && g < p.Fiyat.Length ? p.Fiyat[g] / rate : 0;
        }

        /// <summary>Seçili para birimi için ayrı fiyat listesi yüklü mü?</summary>
        public static bool HasList(string cur)
        {
            foreach (var u in Store.Urunler)
                if ((cur == "USD" && u.FiyatUsd != null) || (cur == "EUR" && u.FiyatEur != null)) return true;
            return false;
        }

        /// <summary>Ürünler sekmesindeki bir ürünün belirli fiyat grubundaki değerlerini seçili kura göre hesaplar.</summary>
        public static CostInfo Product(UrunRow p, int g, string cur, double rate)
        {
            var s = App.Settings;
            var ci = new CostInfo();
            ci.Price = ListPrice(p, g, cur, rate);

            int ci2 = Store.CalIndexOf(p.Kod);
            if (ci2 >= 0 && ci2 < Store.Calisma.Vals.Count)
            {
                var v = Store.Calisma.Vals[ci2];
                if (g * 2 + 1 < v.Length)
                {
                    if (v[g * 2].HasValue) ci.Mal = v[g * 2].Value / rate;
                    if (v[g * 2 + 1].HasValue) ci.Isc = v[g * 2 + 1].Value / rate;
                }
            }
            if (ci.Mal.HasValue || ci.Isc.HasValue)
                ci.Nihai = ((ci.Mal ?? 0) + (ci.Isc ?? 0)) * (1 + s.Nakliye + s.Faaliyet);
            return ci;
        }
    }
}
