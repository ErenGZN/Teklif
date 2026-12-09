using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>
    /// Online Satış Formu ve SSH formu için Ürünler sekmesi.
    /// Online: C-J (linkteki A-H), L malzeme / M işçilik (Maliyet sekmesinden), nihai maliyet ve kar.
    /// SSH: parça kodu, tanım, malzeme, işçilik (linkteki E-J), nihai maliyet ve birim fiyat.
    /// </summary>
    public class ProductsView2 : UserControl
    {
        DataGridView grid;
        ComboBox cmbCur;
        Label lblRate, lblStatus;
        NumericUpDown numFaal, numNak, numIsk;
        TextBox txtSearch;
        CheckBox chkOnly;
        Button btnUpdate, btnKur, bCols;
        List<int> view = new List<int>();
        bool loading;
        int lastJump = -1, lastFound = -1;
        static readonly Bitmap blank = new Bitmap(1, 1);
        bool Online => App.IsOnline;

        public ProductsView2()
        {
            Dock = DockStyle.Fill;
            Theme.DoubleBuffer(this);
            BuildUi();
            App.Changed += OnAppChanged;
            ImageService.Loaded += OnImageLoaded;
            Disposed += (s, e) => { App.Changed -= OnAppChanged; ImageService.Loaded -= OnImageLoaded; };
            ReloadAll();
        }

        void BuildUi()
        {
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 8, 4), WrapContents = true };
            Func<string, Label> lbl = t => new Label { Text = t, AutoSize = true, Margin = new Padding(8, 8, 2, 0), Font = Theme.UIBold };
            top.Controls.Add(lbl("Kur Seçiniz"));
            cmbCur = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100, Margin = new Padding(2, 4, 2, 0) };
            cmbCur.Items.AddRange(new object[] { "₺-TL", "$-Dolar", "€-Euro" });
            cmbCur.SelectedIndexChanged += (s, e) => { if (loading) return; App.Settings.Currency = U.CurFromDisplay((string)cmbCur.SelectedItem); App.SaveSettings(); App.Raise("currency"); };
            top.Controls.Add(cmbCur);
            lblRate = new Label { AutoSize = true, Margin = new Padding(4, 8, 14, 0), Tag = "sub" }; top.Controls.Add(lblRate);

            if (Online)
            {
                top.Controls.Add(lbl("Faaliyet %")); numFaal = Num(); numFaal.ValueChanged += RatesChanged; top.Controls.Add(numFaal);
                top.Controls.Add(lbl("Nakliye %")); numNak = Num(); numNak.ValueChanged += RatesChanged; top.Controls.Add(numNak);
                top.Controls.Add(lbl("İskonto %")); numIsk = Num(); numIsk.ValueChanged += RatesChanged; top.Controls.Add(numIsk);
            }
            top.Controls.Add(lbl("Ürün ara"));
            txtSearch = new TextBox { Width = 190, Margin = new Padding(2, 4, 2, 0) };
            txtSearch.TextChanged += (s, e) => lastFound = -1;
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { GoTo(); e.SuppressKeyPress = true; } };
            top.Controls.Add(txtSearch);
            top.Controls.Add(Theme.MakeButton("Git", (s, e) => GoTo(), true));
            chkOnly = new CheckBox { Text = "Sadece seçilenler", AutoSize = true, Margin = new Padding(4, 8, 10, 0) };
            chkOnly.CheckedChanged += (s, e) => { if (!loading) RebuildView(); };
            top.Controls.Add(chkOnly);
            top.Controls.Add(Theme.MakeButton("Sonraki seçili ▶", (s, e) => NextSelected(), true));
            top.Controls.Add(Theme.MakeButton("Seçimleri temizle", (s, e) => ClearSelection(), true));
            var bCust = Theme.MakeButton("➕ Özel Ürün Ekle", (s, e) => CustomItemDialog.AddNew(this)); top.Controls.Add(bCust);
            btnUpdate = Theme.MakeButton("⟳ Veri Güncelle", async (s, e) => await RunJob("Urunler")); top.Controls.Add(btnUpdate);
            btnKur = Theme.MakeButton("💱 Kur Güncelle", async (s, e) => await RunJob("Kurlar")); top.Controls.Add(btnKur);
            bCols = Theme.MakeButton("⚙ Sütun Ayarları", (s, e) => new SourceConfigDialog("Urunler").ShowDialog(this), true); bCols.Visible = App.Unlocked; top.Controls.Add(bCols);

            lblStatus = new Label { Dock = DockStyle.Bottom, Height = 24, Padding = new Padding(8, 4, 0, 0), Tag = "sub" };
            grid = new DataGridView
            {
                Dock = DockStyle.Fill, VirtualMode = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowTemplate = { Height = 56 }, SelectionMode = DataGridViewSelectionMode.FullRowSelect, ColumnHeadersHeight = 44,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing, MultiSelect = false
            };
            Theme.DoubleBuffer(grid);
            grid.CellValueNeeded += Grid_CellValueNeeded;
            grid.CellValuePushed += Grid_CellValuePushed;
            grid.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= view.Count) return;
                LineState ls;
                if (App.Offer.Lines.TryGetValue(Store.Urunler[view[e.RowIndex]].Kod, out ls) && ls.Selected) e.CellStyle.BackColor = Theme.P.Select;
            };
            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.DataError += (s, e) => { e.ThrowException = false; };
            Controls.Add(grid); Controls.Add(lblStatus); Controls.Add(top);
            Theme.Apply(this);
        }

        NumericUpDown Num() { return new NumericUpDown { DecimalPlaces = 2, Minimum = 0, Maximum = 500, Width = 70, Margin = new Padding(2, 4, 8, 0) }; }

        // kolon dizilimi
        string[] Heads()
        {
            var cfg = App.Settings.Src("Urunler");
            Func<string, string> T = k => { var c = cfg.Columns.FirstOrDefault(x => x.Key == k); return c == null ? k : c.Title; };
            if (Online) return new[] { "Seç", "Görsel", T("kategori"), T("kod2"), T("kod"), T("v2"), T("v3"), T("tanim"), T("renk"), T("fiyat0"), "Teklif (KDV hariç, iskontolu)", "Malzeme", "İşçilik", "Nihai Maliyet", "Kar" };
            return new[] { "Seç", "Görsel", "Kategori", T("kod"), T("tanim"), T("malzeme"), T("iscilik"), "Nihai Maliyet", "Birim Fiyat" };
        }

        void BuildColumns()
        {
            grid.Columns.Clear();
            var h = Heads();
            for (int i = 0; i < h.Length; i++)
            {
                DataGridViewColumn c;
                if (i == 0) c = new DataGridViewCheckBoxColumn { Width = 44, Frozen = true };
                else if (i == 1) c = new DataGridViewImageColumn { Width = 80, ImageLayout = DataGridViewImageCellLayout.Zoom, Frozen = true, DefaultCellStyle = { NullValue = null } };
                else c = new DataGridViewTextBoxColumn { ReadOnly = true };
                c.HeaderText = h[i];
                bool num = Online ? i >= 9 : i >= 5;
                bool wide = Online ? (i == 7) : (i == 4);
                c.Width = wide ? 280 : (num ? 105 : (i == 2 ? 120 : 110));
                if (num) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                if (wide) c.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                grid.Columns.Add(c);
            }
            Theme.StyleGrid(grid);
        }

        void OnAppChanged(string why)
        {
            if (IsDisposed) return;
            if (why == "data:Urunler") { UpdateHeaderInfo(); RebuildView(); }
            else if (why == "currency" || why == "data:Kurlar" || why == "data:Maliyet") { UpdateHeaderInfo(); grid.Invalidate(); UpdateStatus(); }
            else if (why == "settings") ReloadAll();
            else if (why == "theme") { Theme.Apply(this); grid.Invalidate(); }
            else if (why == "offer") grid.Invalidate();
            else if (why == "lock") bCols.Visible = App.Unlocked;
        }

        void OnImageLoaded(string kod) { if (IsDisposed || !IsHandleCreated) return; try { BeginInvoke(new Action(() => grid.Invalidate())); } catch { } }

        void ReloadAll()
        {
            loading = true;
            BuildColumns();
            cmbCur.SelectedItem = U.CurDisplay(App.Settings.Currency);
            if (Online) { numFaal.Value = (decimal)(App.Settings.Faaliyet * 100); numNak.Value = (decimal)(App.Settings.Nakliye * 100); numIsk.Value = (decimal)(App.Settings.OnlineIskonto * 100); }
            loading = false;
            UpdateHeaderInfo(); RebuildView();
        }

        void RatesChanged(object sender, EventArgs e)
        {
            if (loading) return;
            App.Settings.Faaliyet = (double)numFaal.Value / 100.0; App.Settings.Nakliye = (double)numNak.Value / 100.0; App.Settings.OnlineIskonto = (double)numIsk.Value / 100.0;
            App.SaveSettings(); grid.Invalidate();
            App.Raise("offer");
        }

        void UpdateHeaderInfo()
        {
            string cur = App.Currency; var k = Store.LatestKur();
            if (cur == "TL" || k == null) lblRate.Text = cur == "TL" ? "Kur: 1 ₺" : "Kur verisi yok";
            else lblRate.Text = "1 " + U.CurSymbol(cur) + " = " + (cur == "USD" ? k.Usd : k.Eur).ToString("N4", U.TR) + " ₺   (" + k.Date.ToString("dd.MM.yyyy") + ")";
            if (cur != "TL" && Calc.HasList(cur)) lblRate.Text += "   |   " + U.CurSymbol(cur) + " fiyat listesi kullanılıyor";
        }

        void UpdateStatus()
        {
            int sel = App.Offer.Lines.Count(x => x.Value.Selected);
            lblStatus.Text = "  " + Store.Urunler.Count.ToString("N0", U.TR) + " ürün   |   Teklif için seçili: " + sel + "   |   Görünen: " + view.Count.ToString("N0", U.TR);
        }

        void RebuildView()
        {
            view = new List<int>(Store.Urunler.Count);
            for (int i = 0; i < Store.Urunler.Count; i++)
            {
                if (chkOnly.Checked) { LineState l; if (!App.Offer.Lines.TryGetValue(Store.Urunler[i].Kod, out l) || !l.Selected) continue; }
                view.Add(i);
            }
            grid.RowCount = 0; grid.RowCount = view.Count; grid.Invalidate(); UpdateStatus();
        }

        string M(double? v) { return v.HasValue ? U.Money(v.Value, App.Currency) : ""; }

        void Grid_CellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= view.Count) return;
            var p = Store.Urunler[view[e.RowIndex]]; int c = e.ColumnIndex;
            double rate = Store.Rate(App.Currency); var s = App.Settings;
            LineState ls; App.Offer.Lines.TryGetValue(p.Kod, out ls);
            if (c == 0) { e.Value = ls != null && ls.Selected; return; }
            if (c == 1) { e.Value = ImageService.Get(p.Kod, 60) ?? blank; return; }
            if (Online)
            {
                double? mal = p.Mal.HasValue ? p.Mal / rate : null, isc = p.Isc.HasValue ? p.Isc / rate : null;
                double? nih = (mal.HasValue || isc.HasValue) ? ((mal ?? 0) + (isc ?? 0)) * (1 + s.Faaliyet + s.Nakliye) : (double?)null;
                double fiyat = Calc.ListPrice(p, 0, App.Currency, rate), teklif = fiyat / 1.1 * (1 - s.OnlineIskonto);
                switch (c)
                {
                    case 2: e.Value = p.KategoriC(App.Currency); break; case 3: e.Value = p.Kod2; break; case 4: e.Value = p.Kod; break;
                    case 5: e.Value = p.GC(App.Currency); break; case 6: e.Value = p.DC(App.Currency); break; case 7: e.Value = p.TanimC(App.Currency); break; case 8: e.Value = p.RenkC(App.Currency); break;
                    case 9: e.Value = M(fiyat); break; case 10: e.Value = M(teklif); break; case 11: e.Value = M(mal); break; case 12: e.Value = M(isc); break;
                    case 13: e.Value = M(nih); break; case 14: e.Value = nih.HasValue && nih.Value > 0 ? U.Pct(teklif / nih.Value - 1) : ""; break;
                }
            }
            else
            {
                double mal = (p.Mal ?? 0) / rate, isc = (p.Isc ?? 0) / rate, ham = mal + isc, nih = ham * (1 + s.Faaliyet + s.Nakliye + s.Montaj);
                switch (c)
                {
                    case 2: e.Value = p.Kategori; break; case 3: e.Value = p.Kod; break; case 4: e.Value = p.Tanim; break;
                    case 5: e.Value = M(mal); break; case 6: e.Value = M(isc); break; case 7: e.Value = M(nih); break;
                    case 8: e.Value = M(nih * (1 + OfferCalc.KarFor((p.Mal ?? 0) + (p.Isc ?? 0)))); break;
                }
            }
        }

        void Grid_CellValuePushed(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= view.Count || e.ColumnIndex != 0) return;
            var p = Store.Urunler[view[e.RowIndex]];
            App.Offer.Line(p.Kod).Selected = e.Value is bool && (bool)e.Value;
            App.SaveOffer(); grid.InvalidateRow(e.RowIndex); UpdateStatus();
            if (chkOnly.Checked) BeginInvoke(new Action(RebuildView));
            App.Raise("offer");
        }

        /// <summary>Kod, ürün adı, tanım, renk ve kategoride arar; tekrar basınca sıradaki eşleşmeye gider.</summary>
        void GoTo()
        {
            string q = txtSearch.Text.Trim();
            if (q == "") { MessageBox.Show("Lütfen aranacak ürün kodu, adı veya tanımını girin.", "Bilgi"); return; }
            var words = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Func<int, bool> match = r =>
            {
                var p = Store.Urunler[view[r]]; string hay = p.Kod + " " + p.Kod2 + " " + p.Tanim + " " + p.Renk + " " + p.Kategori + " " + p.G + " " + p.D;
                return words.All(w => hay.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0 || hay.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
            };
            int row = -1;
            for (int pass = 0; pass < 2 && row < 0; pass++) for (int r = pass == 0 ? lastFound + 1 : 0; r < view.Count; r++) if (match(r)) { row = r; break; }
            if (row < 0) { MessageBox.Show("Aradığınız ürün bulunamadı.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            lastFound = row; SelectRow(row);
        }

        void SelectRow(int row)
        {
            grid.ClearSelection(); grid.FirstDisplayedScrollingRowIndex = Math.Max(0, row - 2);
            grid.Rows[row].Selected = true; grid.CurrentCell = grid.Rows[row].Cells[2];
        }

        void NextSelected()
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int r = pass == 0 ? lastJump + 1 : 0; r < view.Count; r++)
                { LineState ls; if (App.Offer.Lines.TryGetValue(Store.Urunler[view[r]].Kod, out ls) && ls.Selected) { lastJump = r; SelectRow(r); return; } }
                lastJump = -1;
            }
            MessageBox.Show("Henüz teklif için ürün seçilmedi.", "Bilgi");
        }

        void ClearSelection()
        {
            if (MessageBox.Show("Teklif için seçilen tüm ürünler temizlensin mi?", "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            App.Offer.Lines.Clear(); App.Offer.Custom.Clear(); App.SaveOffer(); lastJump = -1; RebuildView(); App.Raise("offer");
        }

        async System.Threading.Tasks.Task RunJob(string job)
        {
            btnUpdate.Enabled = btnKur.Enabled = false;
            try
            {
                string res = await System.Threading.Tasks.Task.Run(() => SyncService.RunAsync(job, s => BeginInvoke(new Action(() => lblStatus.Text = "  " + s))));
                lblStatus.Text = "  " + res.Replace("\n", "  |  "); UpdateHeaderInfo(); RebuildView();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { btnUpdate.Enabled = btnKur.Enabled = true; }
        }
    }
}
