using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace TeklifApp.Core
{
    /// <summary>
    /// Excel'deki VBA senkron makrolarının (UrunSenkron_Delta, CalismaDosyasi_Senkron, Maliyetler_Senkron,
    /// Maliyet_Senkron, TariheGoreKurGetir) karşılığı. Arka planda çalışır, arayüzü kilitlemez.
    /// </summary>
    public static class SyncService
    {
        /// <summary>Güncelleme sırasında oluşan, işi durdurmayan uyarılar (örn. $ fiyat listesi alınamadı).</summary>
        public static readonly List<string> Warn = new List<string>();
        static readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        public static volatile bool Busy;

        /// <summary>Aktif formun veri işleri (Tümünü güncelle bu sırayla çalışır).</summary>
        public static string[] AllJobs
        {
            get
            {
                if (App.IsKurumsal) return new[] { "Maliyet", "Maliyetler", "Calisma", "Urunler", "Kurlar" };
                if (App.IsOnline) return new[] { "Maliyet", "Urunler", "Kurlar" };
                return new[] { "Urunler", "Kurlar" };
            }
        }

        public static string JobTitle(string job)
        {
            switch (job)
            {
                case "Maliyet": return "Maliyet";
                case "Maliyetler": return "Maliyetler";
                case "Calisma": return "Çalışma Dosyası";
                case "Urunler": return "Ürünler";
                case "Kurlar": return "Kurlar";
                case "Urunler_USD": return "Ürünler — $ Fiyat Listesi";
                case "Urunler_EUR": return "Ürünler — € Fiyat Listesi";
                default: return "Tüm veriler";
            }
        }

        /// <summary>İşi çalıştırır. job: Maliyet, Maliyetler, Calisma, Urunler, Kurlar, Tumu</summary>
        public static async Task<string> RunAsync(string job, Action<string> progress = null, CancellationToken ct = default, string taskId = null)
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            Busy = true;
            TaskMonitor.Begin(job, taskId);
            string finalResult = "";
            try
            {
                var log = new List<string>();
                Action<string> say = s => { progress?.Invoke(s); };

                var jobs = job == "Tumu" ? AllJobs.ToList() : new List<string> { job };
                var changed = new List<string>();
                foreach (var j in jobs)
                {
                    try
                    {
                        say(JobTitle(j) + " güncelleniyor...");
                        bool ch = await RunOne(j, say, ct).ConfigureAwait(false);
                        log.Add(JobTitle(j) + ": " + (ch ? "güncellendi" : "değişiklik yok"));
                        if (ch) changed.Add(j);
                        lock (Warn) { foreach (var w in Warn) log.Add("  Uyarı: " + w); Warn.Clear(); }
                    }
                    catch (Exception ex)
                    {
                        log.Add(JobTitle(j) + ": HATA - " + ex.Message);
                    }
                }

                // Zincirleme yeniden hesaplama: sadece bir kez ve en sonda
                if (!App.IsKurumsal)
                {
                    if (App.IsOnline && (changed.Contains("Maliyet") || changed.Contains("Urunler"))) { say("Maliyetler Ürünler'e işleniyor..."); Store.RebuildOnline(); }
                }
                else if (changed.Contains("Maliyet") || changed.Contains("Maliyetler"))
                {
                    say("Maliyetler ve Çalışma Dosyası hesaplanıyor...");
                    Store.RebuildFrom("Maliyetler");
                    Store.Save("Maliyetler"); Store.Save("Calisma"); Store.Save("Urunler");
                }
                else if (changed.Contains("Calisma"))
                {
                    Store.RebuildFrom("Calisma"); Store.Save("Calisma");
                }
                if (changed.Contains("Urunler")) { Store.RebuildFrom("Urunler"); Store.Save("Urunler"); }

                foreach (var c in changed) App.Raise("data:" + c);
                if (changed.Contains("Maliyet") || changed.Contains("Maliyetler"))
                { App.Raise("data:Calisma"); App.Raise("data:Urunler"); App.Raise("data:Maliyetler"); }
                if (changed.Count > 0) App.Raise("offer");

                finalResult = string.Join("\n", log);
                return finalResult;
            }
            finally { TaskMonitor.End(job, taskId, finalResult); App.Raise("taskstatus"); Busy = false; gate.Release(); }
        }

        static async Task<bool> RunOne(string job, Action<string> say, CancellationToken ct)
        {
            switch (job)
            {
                case "Maliyet": return await SyncMaliyet(say, ct).ConfigureAwait(false);
                case "Maliyetler": return await SyncMaliyetler(say, ct).ConfigureAwait(false);
                case "Calisma": return await SyncCalisma(say, ct).ConfigureAwait(false);
                case "Urunler": return await SyncUrunler(say, ct).ConfigureAwait(false);
                case "Kurlar": return await SyncKurlar(say, ct).ConfigureAwait(false);
            }
            return false;
        }

        // ---------------------------------------------------------------
        static string Sha(StringBuilder sb)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));
        }

        static int MaxCol(SourceConfig cfg)
        {
            int m = 0;
            foreach (var c in cfg.Columns) m = Math.Max(m, U.Col(c.Letter));
            return m;
        }

        /// <summary>
        /// Kaynağın "etkin" ayarı. Excel/CSV için aynıdır. XML/JSON için alan yolları sanal sütunlara (A, B, C...) çevrilir;
        /// böylece güncelleme kodu kaynak türünü bilmeden aynı şekilde çalışır. Sanal satır 1 = başlık, 2+ = kayıtlar.
        /// </summary>
        public static SourceConfig Eff(SourceConfig cfg)
        {
            string f = (cfg.Format ?? "excel").ToLowerInvariant();
            if (f != "xml" && f != "json") return cfg;
            var e = new SourceConfig { Name = cfg.Name, Url = cfg.Url, Format = f, RecordPath = cfg.RecordPath, Headers = cfg.Headers, Sheet = "", HeaderRow = 1, DataStartRow = 2 };
            for (int i = 0; i < cfg.Columns.Count; i++)
                e.Columns.Add(new ColMap { Key = cfg.Columns[i].Key, Title = cfg.Columns[i].Title, Path = cfg.Columns[i].Path, Letter = U.ColName(i) });
            return e;
        }

        static async Task<List<string[]>> ReadSource(SourceConfig cfg, int firstRow, Action<string> say, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(cfg.Url)) throw new Exception("Bağlantı (link) ayarlanmamış. Ayarlar > Veri Kaynakları bölümünden giriniz.");
            say("İndiriliyor: " + cfg.Name);
            string tmp = await Net.FetchToTemp(cfg.Url, ct, cfg.Headers).ConfigureAwait(false);
            try
            {
                say("Okunuyor: " + cfg.Name);
                int max = MaxCol(cfg);
                string f = (cfg.Format ?? "excel").ToLowerInvariant();
                if (f == "xml") return await Task.Run(() => SourceReaders.BuildXml(tmp, cfg).Skip(Math.Max(0, firstRow - 1)).ToList(), ct).ConfigureAwait(false);
                if (f == "json") return await Task.Run(() => SourceReaders.BuildJson(tmp, cfg).Skip(Math.Max(0, firstRow - 1)).ToList(), ct).ConfigureAwait(false);
                if (f == "csv") return await Task.Run(() => SourceReaders.ReadCsv(tmp, max).Skip(Math.Max(0, firstRow - 1)).ToList(), ct).ConfigureAwait(false);
                return await Task.Run(() => XlsxReader.Read(tmp, cfg.Sheet, firstRow, max), ct).ConfigureAwait(false);
            }
            finally { try { File.Delete(tmp); } catch { } }
        }

        /// <summary>Ayar ekranındaki "Önizle": kaynaktan ilk kayıtları, eşleştirilen alanlarla birlikte getirir (hiçbir şey kaydetmez).</summary>
        public static async Task<List<string[]>> PreviewAsync(SourceConfig cfg, int max = 25)
        {
            var eff = Eff(cfg);
            var rows = await ReadSource(eff, eff.DataStartRow, s => { }, default(CancellationToken)).ConfigureAwait(false);
            return rows.Take(max).Select(r => eff.Columns.Select(c => Cell(r, c.Letter)).ToArray()).ToList();
        }

        /// <summary>Ayar ekranındaki "Örnek kayıt": hangi alan yolunu yazacağınızı görmek için ham yapıyı gösterir.</summary>
        public static async Task<string> SampleAsync(SourceConfig cfg)
        {
            if (string.IsNullOrWhiteSpace(cfg.Url)) throw new Exception("Önce bağlantıyı (link) girin.");
            string tmp = await Net.FetchToTemp(cfg.Url, default(CancellationToken), cfg.Headers).ConfigureAwait(false);
            try { return await Task.Run(() => SourceReaders.Sample(tmp, cfg)).ConfigureAwait(false); }
            finally { try { File.Delete(tmp); } catch { } }
        }

        static string Cell(string[] row, string letter)
        {
            int c = U.Col(letter);
            return c >= 0 && c < row.Length ? row[c] : "";
        }

        // ------------------------------ MALİYET ------------------------------
        static async Task<bool> SyncMaliyet(Action<string> say, CancellationToken ct)
        {
            var cfg = Eff(App.Settings.Src("Maliyet"));
            var rows = await ReadSource(cfg, cfg.DataStartRow, say, ct).ConfigureAwait(false);
            string lk = cfg.Columns.First(c => c.Key == "kod").Letter;
            string lm = cfg.Columns.First(c => c.Key == "malzeme").Letter;
            string li = cfg.Columns.First(c => c.Key == "iscilik").Letter;

            var t = new MaliyetTable();
            var sb = new StringBuilder();
            foreach (var r in rows)
            {
                string kod = U.Clean(Cell(r, lk));
                if (kod == "") continue;
                double m = U.Num(Cell(r, lm)), i = U.Num(Cell(r, li));
                t.Kod.Add(kod); t.Mal.Add(m); t.Isc.Add(i);
                sb.Append(kod).Append('|').Append(m.ToString("R", U.INV)).Append('|').Append(i.ToString("R", U.INV)).Append('\n');
            }
            string h = Sha(sb);
            if (Store.Hashes.TryGetValue("Maliyet", out var old) && old == h && Store.Maliyet.Kod.Count == t.Kod.Count) return false;
            lock (Store.Lock) { Store.Maliyet = t; Store.Hashes["Maliyet"] = h; }
            Store.Save("Maliyet");
            return true;
        }

        // ------------------------------ MALİYETLER ------------------------------
        static async Task<bool> SyncMaliyetler(Action<string> say, CancellationToken ct)
        {
            var cfg = Eff(App.Settings.Src("Maliyetler"));
            var rows = await ReadSource(cfg, cfg.HeaderRow, say, ct).ConfigureAwait(false);
            if (rows.Count == 0) throw new Exception("Kaynak sayfa boş.");

            var t = new MaliyetlerTable();
            var sb = new StringBuilder();
            // başlık satırı (ilk satır) ile birlikte alınır
            string[] head = new string[cfg.Columns.Count];
            for (int j = 0; j < cfg.Columns.Count; j++) head[j] = U.Clean(Cell(rows[0], cfg.Columns[j].Letter));
            t.Headers = head;

            int iKey = cfg.Idx("no");
            for (int i = cfg.DataStartRow - cfg.HeaderRow; i < rows.Count; i++)
            {
                var src = rows[i];
                var row = new string[cfg.Columns.Count];
                for (int j = 0; j < row.Length; j++) row[j] = U.Clean(Cell(src, cfg.Columns[j].Letter));
                if (iKey >= 0 && row[iKey] == "") continue;
                t.Rows.Add(row);
                sb.Append(string.Join("|", row)).Append('\n');
            }
            string h = Sha(sb);
            if (Store.Hashes.TryGetValue("Maliyetler", out var old) && old == h && Store.Maliyetler.Rows.Count == t.Rows.Count) return false;
            lock (Store.Lock) { Store.Maliyetler = t; Store.Hashes["Maliyetler"] = h; }
            return true;   // Save + hesaplama RunAsync sonunda
        }

        // ------------------------------ ÇALIŞMA DOSYASI ------------------------------
        static async Task<bool> SyncCalisma(Action<string> say, CancellationToken ct)
        {
            var cfg = Eff(App.Settings.Src("Calisma"));
            var rows = await ReadSource(cfg, cfg.HeaderRow, say, ct).ConfigureAwait(false);
            if (rows.Count == 0) throw new Exception("Kaynak sayfa boş.");

            var t = new CalismaTable();
            var sb = new StringBuilder();
            string[] head = new string[cfg.Columns.Count];
            for (int j = 0; j < head.Length; j++) head[j] = U.Clean(Cell(rows[0], cfg.Columns[j].Letter));
            t.Headers = head;

            int iKey = cfg.Idx("kod");
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = cfg.DataStartRow - cfg.HeaderRow; i < rows.Count; i++)
            {
                var src = rows[i];
                var row = new string[cfg.Columns.Count];
                for (int j = 0; j < row.Length; j++) row[j] = U.Clean(Cell(src, cfg.Columns[j].Letter));
                if (iKey >= 0 && (row[iKey] == "" || !seen.Add(row[iKey]))) continue;
                t.Rows.Add(row);
                sb.Append(string.Join("|", row)).Append('\n');
            }
            // Grup tanımları değiştiyse yeniden hesaplanması gerekir
            foreach (var g in App.Settings.Groups) sb.Append(g.Variant).Append(';');
            string h = Sha(sb);
            if (Store.Hashes.TryGetValue("Calisma", out var old) && old == h && Store.Calisma.Rows.Count == t.Rows.Count) return false;
            lock (Store.Lock) { Store.Calisma = t; Store.Hashes["Calisma"] = h; }
            Store.RebuildCalisma();   // sadece veri güncellenince hesaplanır
            return true;
        }

        // ------------------------------ ÜRÜNLER ------------------------------
        /// <summary>
        /// İsteğe bağlı $ ve € fiyat listeleri (Urunler_USD / Urunler_EUR kaynakları). Ürün koduyla eşleşen fiyatlar
        /// ürüne işlenir; liste yoksa veya ürün listede yoksa fiyat ₺ listesinden günlük kurla çevrilir.
        /// </summary>
        static async Task ApplyCurrencyLists(List<UrunRow> list, StringBuilder sb, Action<string> say, CancellationToken ct)
        {
            foreach (var cur in new[] { "USD", "EUR" })
            {
                string key = "Urunler_" + cur;
                if (!App.Settings.Sources.ContainsKey(key)) continue;
                var cfg = Eff(App.Settings.Src(key));
                if (string.IsNullOrWhiteSpace(cfg.Url)) continue;
                try
                {
                    var rows = await ReadSource(cfg, cfg.DataStartRow, say, ct).ConfigureAwait(false);
                    var kc = cfg.Columns.FirstOrDefault(c => c.Key == "kod");
                    if (kc == null) throw new Exception("'Ürün kodu' sütunu tanımlı değil.");
                    int n = App.IsKurumsal ? Math.Max(1, App.Settings.Groups.Count) : 1;
                    var map = new Dictionary<string, Tuple<double[], UrunAlt>>(StringComparer.OrdinalIgnoreCase);
                    foreach (var r in rows)
                    {
                        string kod = U.Clean(Cell(r, kc.Letter));
                        if (kod == "" || map.ContainsKey(kod)) continue;
                        var arr = new double[n];
                        for (int g = 0; g < n; g++)
                        {
                            string pk = App.IsKurumsal && g < App.Settings.Groups.Count ? App.Settings.Groups[g].PriceKey : "fiyat0";
                            var cm = cfg.Columns.FirstOrDefault(c => c.Key == pk);
                            arr[g] = cm == null ? 0 : U.Num(Cell(r, cm.Letter));
                        }
                        Func<string, string> txt = k => { var cm = cfg.Columns.FirstOrDefault(c => c.Key == k); return cm == null ? "" : U.Clean(Cell(r, cm.Letter)); };
                        var alt = new UrunAlt { Tanim = txt("tanim"), G = txt("g"), D = txt("d"), Y = txt("y"), Aciklama = txt("aciklama"), Renk = txt("renk"), Kategori = txt("kategori") };
                        map[kod] = Tuple.Create(arr, alt);
                    }
                    int matched = 0;
                    foreach (var u in list)
                    {
                        Tuple<double[], UrunAlt> t;
                        if (!map.TryGetValue(u.Kod, out t)) continue;
                        if (cur == "USD") { u.FiyatUsd = t.Item1; u.AltUsd = t.Item2; } else { u.FiyatEur = t.Item1; u.AltEur = t.Item2; }
                        matched++;
                    }
                    if (matched == 0) Warn.Add((cur == "USD" ? "$" : "€") + " fiyat listesindeki hiçbir ürün koduyla eşleşme yok; ₺ listesi kurla çevrilecek. Kod sütununu kontrol edin.");
                }
                catch (Exception ex) { Warn.Add((cur == "USD" ? "$" : "€") + " fiyat listesi alınamadı: " + ex.Message + " (₺ listesi kurla çevrilecek)"); }
            }
            foreach (var u in list)
            {
                if (u.FiyatUsd != null) sb.Append("U").Append(string.Join(";", u.FiyatUsd.Select(x => x.ToString("R", U.INV)))).Append('|').Append(AltKey(u.AltUsd)).Append('\n');
                if (u.FiyatEur != null) sb.Append("E").Append(string.Join(";", u.FiyatEur.Select(x => x.ToString("R", U.INV)))).Append('|').Append(AltKey(u.AltEur)).Append('\n');
            }
        }

        static string AltKey(UrunAlt a)
        {
            return a == null ? "" : string.Join("~", new[] { a.Tanim, a.G, a.D, a.Y, a.Aciklama, a.Renk, a.Kategori });
        }

        static async Task<bool> SyncUrunlerOther(Action<string> say, CancellationToken ct)
        {
            var cfg = Eff(App.Settings.Src("Urunler"));
            var rows = await ReadSource(cfg, cfg.DataStartRow, say, ct).ConfigureAwait(false);
            Func<string, string> L = key => { var c = cfg.Columns.FirstOrDefault(x => x.Key == key); return c == null ? "" : c.Letter; };
            var list = new List<UrunRow>(); var sb = new StringBuilder();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string curCat = "";
            foreach (var r in rows)
            {
                string kod = U.Clean(Cell(r, L("kod"))), tanim = U.Clean(Cell(r, L("tanim")));
                if (App.IsSsh && kod == "") { if (tanim != "") curCat = tanim; continue; }   // SSH: kodsuz satır = kategori başlığı
                if (kod == "" || !seen.Add(kod)) continue;
                var u = new UrunRow { Kod = kod, Tanim = tanim, Fiyat = new double[1] };
                if (App.IsSsh) { u.Kategori = curCat; u.Mal = U.Num(Cell(r, L("malzeme"))); u.Isc = U.Num(Cell(r, L("iscilik"))); }
                else
                {
                    u.Kategori = U.Clean(Cell(r, L("kategori"))); u.Kod2 = U.Clean(Cell(r, L("kod2"))); u.Renk = U.Clean(Cell(r, L("renk")));
                    u.G = U.Clean(Cell(r, L("v2"))); u.D = U.Clean(Cell(r, L("v3"))); u.Fiyat[0] = U.Num(Cell(r, L("fiyat0")));
                }
                list.Add(u);
                sb.Append(u.Kod).Append('|').Append(u.Kod2).Append('|').Append(u.Tanim).Append('|').Append(u.Renk).Append('|').Append(u.Kategori).Append('|')
                  .Append(u.Fiyat[0].ToString("R", U.INV)).Append('|').Append((u.Mal ?? 0).ToString("R", U.INV)).Append('|').Append((u.Isc ?? 0).ToString("R", U.INV)).Append('\n');
            }
            await ApplyCurrencyLists(list, sb, say, ct).ConfigureAwait(false);
            string h = Sha(sb);
            if (Store.Hashes.TryGetValue("Urunler", out var old) && old == h && Store.Urunler.Count == list.Count) return false;
            lock (Store.Lock) { Store.Urunler = list; Store.Hashes["Urunler"] = h; }
            return true;
        }

        static async Task<bool> SyncUrunler(Action<string> say, CancellationToken ct)
        {
            if (!App.IsKurumsal) return await SyncUrunlerOther(say, ct).ConfigureAwait(false);
            var cfg = Eff(App.Settings.Src("Urunler"));
            var rows = await ReadSource(cfg, cfg.DataStartRow, say, ct).ConfigureAwait(false);
            string L(string key) => cfg.Columns.First(c => c.Key == key).Letter;

            var list = new List<UrunRow>();
            var sb = new StringBuilder();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var groups = App.Settings.Groups;
            foreach (var r in rows)
            {
                string kod = U.Clean(Cell(r, L("kod")));
                if (kod == "" || !seen.Add(kod)) continue;
                var u = new UrunRow
                {
                    Kod = kod,
                    Tanim = U.Clean(Cell(r, L("tanim"))),
                    G = U.Clean(Cell(r, L("g"))),
                    D = U.Clean(Cell(r, L("d"))),
                    Y = U.Clean(Cell(r, L("y"))),
                    Aciklama = U.Clean(Cell(r, L("aciklama"))),
                    Fiyat = new double[groups.Count]
                };
                for (int g = 0; g < groups.Count; g++)
                {
                    var cm = cfg.Columns.FirstOrDefault(c => c.Key == groups[g].PriceKey);
                    u.Fiyat[g] = cm == null ? 0 : U.Num(Cell(r, cm.Letter));
                }
                list.Add(u);
                sb.Append(u.Kod).Append('|').Append(u.Tanim).Append('|').Append(u.G).Append('|').Append(u.D).Append('|').Append(u.Y)
                  .Append('|').Append(u.Aciklama).Append('|').Append(string.Join(";", u.Fiyat.Select(x => x.ToString("R", U.INV)))).Append('\n');
            }
            await ApplyCurrencyLists(list, sb, say, ct).ConfigureAwait(false);
            string h = Sha(sb);
            if (Store.Hashes.TryGetValue("Urunler", out var old) && old == h && Store.Urunler.Count == list.Count) return false;
            lock (Store.Lock) { Store.Urunler = list; Store.Hashes["Urunler"] = h; }
            return true;
        }

        // ------------------------------ KURLAR ------------------------------
        static async Task<bool> SyncKurlar(Action<string> say, CancellationToken ct)
        {
            var cfg = Eff(App.Settings.Src("Kurlar"));
            var byDate = new Dictionary<long, KurRow>();
            foreach (var k in Store.Kurlar) byDate[k.T] = k;
            bool changed = false;

            // 1) Bağlantıdaki excelden mevcut kurları olduğu gibi yaz
            if (!string.IsNullOrWhiteSpace(cfg.Url))
            {
                var rows = await ReadSource(cfg, cfg.DataStartRow, say, ct).ConfigureAwait(false);
                string lt = cfg.Columns.First(c => c.Key == "tarih").Letter;
                string lu = cfg.Columns.First(c => c.Key == "usd").Letter;
                string le = cfg.Columns.First(c => c.Key == "eur").Letter;
                string lg = cfg.Columns.First(c => c.Key == "gbp").Letter;
                foreach (var r in rows)
                {
                    DateTime d;
                    if (!U.TryDate(Cell(r, lt), out d)) continue;
                    var nk = new KurRow { T = d.Date.Ticks, Usd = U.Num(Cell(r, lu)), Eur = U.Num(Cell(r, le)), Gbp = U.Num(Cell(r, lg)), Prov = false };
                    KurRow ex;
                    if (!byDate.TryGetValue(nk.T, out ex) || ex.Prov || ex.Usd != nk.Usd || ex.Eur != nk.Eur || ex.Gbp != nk.Gbp)
                    { byDate[nk.T] = nk; changed = true; }
                }
            }

            // 2) Son tarihten bugüne kadar eksik günleri TCMB'den günlük olarak ekle
            say("TCMB günlük kurlar alınıyor...");
            DateTime today = DateTime.Today;
            DateTime last = byDate.Count == 0 ? today.AddDays(-30) : new DateTime(byDate.Keys.Max());

            // Daha önce "taşınmış" (TCMB yayınlamamış) iş günlerini tekrar dene
            foreach (var k in byDate.Values.Where(x => x.Prov && x.Date >= today.AddDays(-10) &&
                        x.Date.DayOfWeek != DayOfWeek.Saturday && x.Date.DayOfWeek != DayOfWeek.Sunday).ToList())
            {
                var v = await FetchTcmb(k.Date, ct).ConfigureAwait(false);
                if (v != null) { k.Usd = v.Item1; k.Eur = v.Item2; k.Gbp = v.Item3; k.Prov = false; changed = true; }
            }

            KurRow prev = byDate.Count == 0 ? null : byDate[byDate.Keys.Max()];
            for (DateTime d = last.AddDays(1); d <= today; d = d.AddDays(1))
            {
                ct.ThrowIfCancellationRequested();
                var v = (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) ? null : await FetchTcmb(d, ct).ConfigureAwait(false);
                KurRow nk;
                if (v != null) nk = new KurRow { T = d.Ticks, Usd = v.Item1, Eur = v.Item2, Gbp = v.Item3, Prov = false };
                else if (prev != null) nk = new KurRow { T = d.Ticks, Usd = prev.Usd, Eur = prev.Eur, Gbp = prev.Gbp, Prov = true };
                else continue;
                byDate[nk.T] = nk;
                prev = nk;
                changed = true;
            }

            if (!changed) return false;
            var list = byDate.Values.OrderBy(x => x.T).ToList();
            lock (Store.Lock) { Store.Kurlar = list; }
            Store.Save("Kurlar");
            return true;
        }

        /// <summary>TCMB günlük kur xml'i (ForexSelling). Yayın yoksa null.</summary>
        static async Task<Tuple<double, double, double>> FetchTcmb(DateTime d, CancellationToken ct)
        {
            try
            {
                string url = "https://www.tcmb.gov.tr/kurlar/" + d.ToString("yyyyMM") + "/" + d.ToString("ddMMyyyy") + ".xml";
                using (var resp = await Net.Http.GetAsync(url, ct).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return null;
                    string xml = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var doc = XDocument.Parse(xml);
                    Func<string, double> get = code =>
                    {
                        var el = doc.Descendants("Currency").FirstOrDefault(x => (string)x.Attribute("CurrencyCode") == code);
                        var fs = el?.Element("ForexSelling");
                        double v;
                        return fs != null && double.TryParse(fs.Value, System.Globalization.NumberStyles.Float, U.INV, out v) ? v : 0;
                    };
                    double usd = get("USD"), eur = get("EUR"), gbp = get("GBP");
                    if (usd <= 0 || eur <= 0) return null;
                    return Tuple.Create(usd, eur, gbp);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { return null; }
        }
    }
}
