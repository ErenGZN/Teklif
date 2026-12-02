using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>
    /// Teklif 2: kategorilere göre özet tablo + kategori bazlı faaliyet/nakliye/montaj kabul oranları.
    /// Oranlar değiştiğinde Teklif ve Teklif 2'deki nihai maliyetler anında güncellenir.
    /// </summary>
    public class Offer2View : UserControl
    {
        DataGridView sum, rates;
        bool loading;

        public Offer2View()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(12);

            var l1 = new Label { Text = "Kategori Özeti (Teklif'teki ürünler)", Font = Theme.Title, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 8) };
            sum = MakeGrid(false);
            sum.Dock = DockStyle.Top; sum.Height = 300;
            var l2 = new Label { Text = "Kabuller (kategori oranları — değişiklik anında uygulanır)", Font = Theme.Title, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 16, 0, 8) };
            rates = MakeGrid(true);
            rates.Dock = DockStyle.Top; rates.Height = 240;

            Controls.Add(rates); Controls.Add(l2); Controls.Add(sum); Controls.Add(l1);
            // Dock sırası: son eklenen en üstte olur → doğru sıra için tersten eklendi

            rates.CellEndEdit += Rates_CellEndEdit;
            App.Changed += OnChanged;
            Disposed += (s, e) => App.Changed -= OnChanged;
            Theme.Apply(this);
            Fill();
        }

        DataGridView MakeGrid(bool editable)
        {
            var g = new DataGridView
            {
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                ReadOnly = !editable, SelectionMode = DataGridViewSelectionMode.CellSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, ColumnHeadersHeight = 36,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
            };
            g.RowTemplate.Height = 32;
            return g;
        }

        void OnChanged(string why)
        {
            if (IsDisposed) return;
            if (why == "offer" || why == "currency" || why == "rates" || why == "settings" || why.StartsWith("data:")) Fill();
            else if (why == "theme") { Theme.Apply(this); }
        }

        void Fill()
        {
            loading = true;
            // ---- özet
            OfferTotals tot;
            var lines = OfferCalc.Lines(out tot);
            string cur = App.Currency;
            sum.Columns.Clear(); sum.Rows.Clear();
            foreach (var h in new[] { "Kategori", "Toplam Adet", "Toplam Tutar", "Toplam Maliyet", "Toplam İşçilik", "Toplam Nihai Maliyet", "Kar" })
                sum.Columns.Add(h, h);
            for (int i = 1; i < sum.Columns.Count; i++) sum.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

            double tq = 0, tt = 0, tm = 0, ti = 0, tn = 0;
            foreach (var c in App.Settings.Categories)
            {
                var ls = lines.Where(x => string.Equals(x.CatKey, c.Key, StringComparison.OrdinalIgnoreCase)).ToList();
                double q = ls.Sum(x => x.S.Qty), t = ls.Sum(x => x.Total), m = ls.Sum(x => x.Mat), ic = ls.Sum(x => x.Isc);
                double n = (m + ic) * (1 + c.Total);
                sum.Rows.Add(c.Key, q.ToString("0.##", U.TR), U.Money(t, cur), U.Money(m, cur), U.Money(ic, cur), U.Money(n, cur), n == 0 ? "0%" : U.Pct(t / n - 1));
                tq += q; tt += t; tm += m; ti += ic; tn += n;
            }
            int r = sum.Rows.Add("TOPLAM", tq.ToString("0.##", U.TR), U.Money(tt, cur), U.Money(tm, cur), U.Money(ti, cur), U.Money(tn, cur), tn == 0 ? "0%" : U.Pct(tt / tn - 1));
            sum.Rows[r].DefaultCellStyle.Font = Theme.UIBold;
            sum.Height = sum.ColumnHeadersHeight + sum.Rows.Count * 32 + 4;

            // ---- oranlar
            rates.Columns.Clear(); rates.Rows.Clear();
            rates.Columns.Add("c", "Kabuller"); rates.Columns[0].ReadOnly = true;
            rates.Columns.Add("f", "Faaliyet (%)"); rates.Columns.Add("n", "Nakliye (%)"); rates.Columns.Add("m", "Montaj (%)");
            foreach (var c in App.Settings.Categories)
                rates.Rows.Add(c.Name, (c.Faaliyet * 100).ToString("0.##", U.TR), (c.Nakliye * 100).ToString("0.##", U.TR), (c.Montaj * 100).ToString("0.##", U.TR));
            for (int i = 1; i < 4; i++) rates.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            rates.Height = rates.ColumnHeadersHeight + rates.Rows.Count * 32 + 4;
            Theme.StyleGrid(sum); Theme.StyleGrid(rates);
            loading = false;
        }

        void Rates_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (loading || e.RowIndex < 0 || e.RowIndex >= App.Settings.Categories.Count || e.ColumnIndex < 1) return;
            var c = App.Settings.Categories[e.RowIndex];
            double v;
            string txt = Convert.ToString(rates.Rows[e.RowIndex].Cells[e.ColumnIndex].Value) ?? "";
            if (!U.TryNum(txt.Replace("%", "").Trim(), out v)) v = 0;
            v = Math.Max(0, v) / 100.0;
            if (e.ColumnIndex == 1) c.Faaliyet = v; else if (e.ColumnIndex == 2) c.Nakliye = v; else c.Montaj = v;
            App.SaveSettings();
            BeginInvoke(new Action(() => App.Raise("rates")));   // Teklif ve Teklif 2 anında yenilenir
        }
    }
}
