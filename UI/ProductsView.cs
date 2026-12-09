using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>
    /// Ürünler sekmesi. Excel'deki "Ürünler" sayfasının karşılığıdır:
    /// A:Seçim, B:Görsel, C:Kod, D:Tanım, E-G:G/D/Y, H:Açıklama, ardından 4 fiyat grubu (Seç, Fiyat, Malzeme, İşçilik, Nihai), son sütun Kategori.
    /// Tüm değerler bellekte hazırdır; sanal (virtual) tablo sayesinde beklemeden kullanılır.
    /// </summary>
    public class ProductsView : UserControl
    {
        DataGridView grid;
        ComboBox cmbCur;
        Label lblRate, lblStatus;
        NumericUpDown numFaal, numNak;
        TextBox txtSearch;
        CheckBox chkOnly;
        Button btnUpdate, btnKur;

        List<int> view = new List<int>();
        CostInfo[][] cache = new CostInfo[0][];
        static readonly Bitmap blank = new Bitmap(1, 1);
        static Bitmap noImage;
        bool loading;
        int lastJump = -1, lastFound = -1;
        RoundButton bCols;

        const int FixedCols = 8;      // Seç, Görsel, Kod, Tanım, G, D, Y, Açıklama
        const int PerGroup = 5;       // Seç, Fiyat, Malzeme, İşçilik, Nihai

        public ProductsView()
        {
            Dock = DockStyle.Fill;
            Theme.DoubleBuffer(this);
            BuildUi();
            App.Changed += OnAppChanged;
            ImageService.Loaded += OnImageLoaded;
            Disposed += (s, e) => { App.Changed -= OnAppChanged; ImageService.Loaded -= OnImageLoaded; };
            ReloadAll();
        }

        // ------------------------------------------------------------------ UI
        void BuildUi()
        {
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 8, 4), WrapContents = true };
            Func<string, Label> lbl = t => new Label { Text = t, AutoSize = true, Margin = new Padding(8, 8, 2, 0), Font = Theme.UIBold };

            top.Controls.Add(lbl("Kur Seçiniz"));
            cmbCur = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100, Margin = new Padding(2, 4, 2, 0) };
            cmbCur.Items.AddRange(new object[] { "₺-TL", "$-Dolar", "€-Euro" });
            cmbCur.SelectedIndexChanged += (s, e) =>
            {
                if (loading) return;
                App.Settings.Currency = U.CurFromDisplay((string)cmbCur.SelectedItem);
                App.SaveSettings();
                App.Raise("currency");
            };
            top.Controls.Add(cmbCur);
            lblRate = new Label { AutoSize = true, Margin = new Padding(4, 8, 14, 0), Tag = "sub" };
            top.Controls.Add(lblRate);

            top.Controls.Add(lbl("Faaliyet %"));
            numFaal = new NumericUpDown { DecimalPlaces = 2, Minimum = 0, Maximum = 500, Width = 70, Margin = new Padding(2, 4, 2, 0) };
            numFaal.ValueChanged += RatesChanged;
            top.Controls.Add(numFaal);
            top.Controls.Add(lbl("Nakliye %"));
            numNak = new NumericUpDown { DecimalPlaces = 2, Minimum = 0, Maximum = 500, Width = 70, Margin = new Padding(2, 4, 12, 0) };
            numNak.ValueChanged += RatesChanged;
            top.Controls.Add(numNak);

            top.Controls.Add(lbl("Ürün ara"));
            txtSearch = new TextBox { Width = 190, Margin = new Padding(2, 4, 2, 0) };
            txtSearch.TextChanged += (s2, e2) => lastFound = -1;
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { GoToCode(); e.SuppressKeyPress = true; } };
            top.Controls.Add(txtSearch);
            var bGo = Theme.MakeButton("Git", (s, e) => GoToCode(), true); bGo.Margin = new Padding(2, 2, 10, 0); top.Controls.Add(bGo);

            chkOnly = new CheckBox { Text = "Sadece seçilenler", AutoSize = true, Margin = new Padding(4, 8, 10, 0) };
            chkOnly.CheckedChanged += (s, e) => { if (!loading) { RebuildView(); } };
            top.Controls.Add(chkOnly);

            var bNext = Theme.MakeButton("Sonraki seçili ▶", (s, e) => NextSelected(), true); bNext.Margin = new Padding(2, 2, 4, 0); top.Controls.Add(bNext);
            var bClr = Theme.MakeButton("Seçimleri temizle", (s, e) => ClearSelection(), true); bClr.Margin = new Padding(2, 2, 4, 0); top.Controls.Add(bClr);
            var bCust = Theme.MakeButton("➕ Özel Ürün Ekle", (s, e) => CustomItemDialog.AddNew(this)); top.Controls.Add(bCust);
            btnUpdate = Theme.MakeButton("⟳ Veri Güncelle", async (s, e) => await RunJob("Urunler"));
            btnUpdate.Margin = new Padding(10, 2, 4, 0); top.Controls.Add(btnUpdate);
            btnKur = Theme.MakeButton("💱 Kur Güncelle", async (s, e) => await RunJob("Kurlar"));
            btnKur.Margin = new Padding(2, 2, 4, 0); top.Controls.Add(btnKur);
            bCols = Theme.MakeButton("⚙ Sütun Ayarları", (s, e) => { new SourceConfigDialog("Urunler").ShowDialog(this); }, true);
            bCols.Margin = new Padding(2, 2, 4, 0); bCols.Visible = App.Unlocked; top.Controls.Add(bCols);

            lblStatus = new Label { Dock = DockStyle.Bottom, Height = 24, Padding = new Padding(8, 4, 0, 0), Tag = "sub" };

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, VirtualMode = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, RowTemplate = { Height = 64 }, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                ColumnHeadersHeight = 52, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                MultiSelect = false
            };
            Theme.DoubleBuffer(grid);
            grid.CellValueNeeded += Grid_CellValueNeeded;
            grid.CellValuePushed += Grid_CellValuePushed;
            grid.CellFormatting += Grid_CellFormatting;
            grid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell)
                    grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            grid.DataError += (s, e) => { e.ThrowException = false; };

            Controls.Add(grid);
            Controls.Add(lblStatus);
            Controls.Add(top);
            Theme.Apply(this);
        }

        void BuildColumns()
        {
            grid.Columns.Clear();
            var cfg = App.Settings.Src("Urunler");
            Func<string, string> T = key => { var c = cfg.Columns.FirstOrDefault(x => x.Key == key); return c == null ? key : c.Title; };

            grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Seç", Width = 44, Frozen = true });
            grid.Columns.Add(new DataGridViewImageColumn { HeaderText = "Görsel", Width = 90, ImageLayout = DataGridViewImageCellLayout.Zoom, Frozen = true, DefaultCellStyle = { NullValue = null } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = T("kod"), Width = 110, Frozen = true, ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = T("tanim"), Width = 260, Frozen = true, ReadOnly = true, DefaultCellStyle = { WrapMode = DataGridViewTriState.True } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = T("g"), Width = 50, ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = T("d"), Width = 50, ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = T("y"), Width = 50, ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = T("aciklama"), Width = 220, ReadOnly = true, DefaultCellStyle = { WrapMode = DataGridViewTriState.True } });

            foreach (var g in App.Settings.Groups)
            {
                Color col = U.Hex(g.Color);
                var cSel = new DataGridViewCheckBoxColumn { HeaderText = g.Title + "\nSeç", Width = 60, Tag = col };
                var cFiy = new DataGridViewTextBoxColumn { HeaderText = g.Title + "\nFiyat", Width = 100, ReadOnly = true, Tag = col };
                var cMal = new DataGridViewTextBoxColumn { HeaderText = "Malzeme", Width = 95, ReadOnly = true, Tag = col };
                var cIsc = new DataGridViewTextBoxColumn { HeaderText = "İşçilik", Width = 95, ReadOnly = true, Tag = col };
                var cNih = new DataGridViewTextBoxColumn { HeaderText = "Nihai Maliyet", Width = 105, ReadOnly = true, Tag = col };
                foreach (var c in new DataGridViewColumn[] { cFiy, cMal, cIsc, cNih }) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                grid.Columns.AddRange(cSel, cFiy, cMal, cIsc, cNih);
            }
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Ürün Kategorisi", Width = 120, ReadOnly = true });
            Theme.StyleGrid(grid);
        }

        // ------------------------------------------------------------------ veri
        void OnAppChanged(string why)
        {
            if (IsDisposed) return;
            if (why == "data:Urunler")
            { RecomputeCache(); UpdateHeaderInfo(); RebuildView(); }      // ürün sayısı değişebilir: görünen liste yeniden kurulur (sondaki yeni ürünler dahil)
            else if (why == "currency" || why == "data:Calisma" || why == "data:Kurlar" || why == "data:Maliyetler")
            { RecomputeCache(); UpdateHeaderInfo(); grid.Invalidate(); UpdateStatus(); }
            else if (why == "settings") ReloadAll();
            else if (why == "theme") { Theme.Apply(this); grid.Invalidate(); }
            else if (why == "offer") grid.Invalidate();
            else if (why == "lock") bCols.Visible = App.Unlocked;
        }

        void OnImageLoaded(string kod)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => grid.Invalidate())); } catch { }
        }

        void ReloadAll()
        {
            loading = true;
            BuildColumns();
            cmbCur.SelectedItem = U.CurDisplay(App.Settings.Currency);
            numFaal.Value = (decimal)(App.Settings.Faaliyet * 100);
            numNak.Value = (decimal)(App.Settings.Nakliye * 100);
            loading = false;
            RecomputeCache();
            UpdateHeaderInfo();
            RebuildView();
        }

        void RecomputeCache()
        {
            string cur = App.Currency;
            double rate = Store.Rate(cur);
            int ng = App.Settings.Groups.Count;
            var list = Store.Urunler;
            cache = new CostInfo[list.Count][];
            for (int i = 0; i < list.Count; i++)
            {
                var arr = new CostInfo[ng];
                for (int g = 0; g < ng; g++) arr[g] = Calc.Product(list[i], g, cur, rate);
                cache[i] = arr;
            }
        }

        void UpdateHeaderInfo()
        {
            string cur = App.Currency;
            var k = Store.LatestKur();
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
                if (chkOnly.Checked)
                {
                    LineState l;
                    if (!App.Offer.Lines.TryGetValue(Store.Urunler[i].Kod, out l) || !l.Selected) continue;
                }
                view.Add(i);
            }
            grid.RowCount = 0;
            grid.RowCount = view.Count;
            grid.Invalidate();
            UpdateStatus();
        }

        // ------------------------------------------------------------------ hücreler
        void Grid_CellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= view.Count) return;
            int pi = view[e.RowIndex];
            var p = Store.Urunler[pi];
            int c = e.ColumnIndex;
            string cur = App.Currency;
            LineState ls;
            App.Offer.Lines.TryGetValue(p.Kod, out ls);

            if (c == 0) e.Value = ls != null && ls.Selected;
            else if (c == 1)
            {
                var im = ImageService.Get(p.Kod, 70);
                e.Value = im ?? blank;
            }
            else if (c == 2) e.Value = p.Kod;
            else if (c == 3) e.Value = p.TanimC(cur);
            else if (c == 4) e.Value = p.GC(cur);
            else if (c == 5) e.Value = p.DC(cur);
            else if (c == 6) e.Value = p.YC(cur);
            else if (c == 7) e.Value = p.AciklamaC(cur);
            else if (c < FixedCols + PerGroup * App.Settings.Groups.Count)
            {
                int g = (c - FixedCols) / PerGroup, k = (c - FixedCols) % PerGroup;
                var ci = pi < cache.Length && g < cache[pi].Length ? cache[pi][g] : new CostInfo();
                bool on = ls == null ? g == 0 : ls.EffGroups().Contains(g);     // birden fazla fiyat grubu seçilebilir
                if (k == 0) e.Value = on;
                else if (k == 1) e.Value = U.Money(ci.Price, cur);
                else if (k == 2) e.Value = U.Money(ci.Mal, cur);
                else if (k == 3) e.Value = U.Money(ci.Isc, cur);
                else e.Value = U.Money(ci.Nihai, cur);
            }
            else e.Value = p.Kategori;
        }

        void Grid_CellValuePushed(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= view.Count) return;
            var p = Store.Urunler[view[e.RowIndex]];
            bool v = e.Value is bool && (bool)e.Value;
            var ls = App.Offer.Line(p.Kod);
            if (e.ColumnIndex == 0)
            {
                ls.Selected = v;
                if (!v && chkOnly.Checked) BeginInvoke(new Action(RebuildView));
            }
            else
            {
                int g = (e.ColumnIndex - FixedCols) / PerGroup, k = (e.ColumnIndex - FixedCols) % PerGroup;
                if (k != 0) return;
                ls.ToggleGroup(g, v);          // her işaretli grup teklifte ayrı satır olur
                // işaret kaldırılırsa varsayılan (ilk grup) geçerli kalır
            }
            App.SaveOffer();
            grid.InvalidateRow(e.RowIndex);
            UpdateStatus();
            App.Raise("offer");
        }

        void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= view.Count) return;
            LineState ls;
            if (!App.Offer.Lines.TryGetValue(Store.Urunler[view[e.RowIndex]].Kod, out ls) || !ls.Selected) return;
            var p = Theme.P;
            e.CellStyle.BackColor = p.Select;                 // seçilen ürünün satır rengi
            int c = e.ColumnIndex;
            int groups = App.Settings.Groups.Count;
            if (c >= FixedCols && c < FixedCols + PerGroup * groups)
            {
                int g = (c - FixedCols) / PerGroup;
                if (ls.EffGroups().Contains(g))                              // seçili fiyat tipi: fiyat/malzeme/işçilik/nihai ayrı renk
                {
                    Color gc = U.Hex(App.Settings.Groups[g].Color);
                    e.CellStyle.BackColor = Theme.Blend(gc, Theme.Dark ? Color.FromArgb(38, 42, 49) : Color.White, 0.42f);
                    e.CellStyle.ForeColor = Theme.Dark ? Color.White : Color.Black;
                    e.CellStyle.Font = Theme.UIBold;
                }
            }
        }

        // ------------------------------------------------------------------ komutlar
        void RatesChanged(object sender, EventArgs e)
        {
            if (loading) return;
            App.Settings.Faaliyet = (double)numFaal.Value / 100.0;
            App.Settings.Nakliye = (double)numNak.Value / 100.0;
            App.SaveSettings();
            RecomputeCache();
            grid.Invalidate();
        }

        /// <summary>Kod, ürün adı, tanım/açıklama ve kategoride arar (birden fazla kelime: hepsi geçmeli). Tekrar basınca sıradaki eşleşmeye gider.</summary>
        void GoToCode()
        {
            string q = txtSearch.Text.Trim();
            if (q == "") { MessageBox.Show("Lütfen aranacak ürün kodu, adı veya tanımını girin.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            var words = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Func<int, bool> match = r =>
            {
                var p = Store.Urunler[view[r]];
                string hay = p.Kod + " " + p.Tanim + " " + p.Aciklama + " " + p.Kategori + " " + p.G + " " + p.D + " " + p.Y;
                foreach (var w in words) if (hay.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) < 0 && hay.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0) return false;
                return true;
            };
            int row = -1;
            for (int pass = 0; pass < 2 && row < 0; pass++)
                for (int r = pass == 0 ? lastFound + 1 : 0; r < view.Count; r++) if (match(r)) { row = r; break; }
            if (row < 0) { MessageBox.Show("Aradığınız ürün bulunamadı.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            lastFound = row;
            SelectRow(row);
        }

        void SelectRow(int row)
        {
            grid.ClearSelection();
            grid.FirstDisplayedScrollingRowIndex = Math.Max(0, row - 2);
            grid.Rows[row].Selected = true;
            grid.CurrentCell = grid.Rows[row].Cells[2];
        }

        void NextSelected()
        {
            for (int pass = 0; pass < 2; pass++)
            {
                int start = pass == 0 ? lastJump + 1 : 0;
                for (int r = start; r < view.Count; r++)
                {
                    LineState ls;
                    if (App.Offer.Lines.TryGetValue(Store.Urunler[view[r]].Kod, out ls) && ls.Selected)
                    { lastJump = r; SelectRow(r); return; }
                }
                if (pass == 0 && lastJump >= 0)
                {
                    MessageBox.Show("Seçili başka ürün yok, başa dönülüyor.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    lastJump = -1;
                }
                else break;
            }
            if (lastJump < 0 && !App.Offer.Lines.Any(x => x.Value.Selected))
                MessageBox.Show("Henüz teklif için ürün seçilmedi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void ClearSelection()
        {
            if (MessageBox.Show("Teklif için seçilen tüm ürünler (miktar ve iskonto bilgileriyle birlikte) temizlensin mi?", "Onay",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            App.Offer.Lines.Clear(); App.Offer.Custom.Clear();
            App.SaveOffer();
            lastJump = -1;
            RebuildView();
            App.Raise("offer");
            MessageBox.Show("Seçili tüm ürünler temizlendi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        async System.Threading.Tasks.Task RunJob(string job)
        {
            btnUpdate.Enabled = btnKur.Enabled = false;
            try
            {
                string res = await System.Threading.Tasks.Task.Run(() => SyncService.RunAsync(job, s => BeginInvoke(new Action(() => lblStatus.Text = "  " + s))));
                lblStatus.Text = "  " + res.Replace("\n", "  |  ");
                RecomputeCache(); UpdateHeaderInfo(); RebuildView();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { btnUpdate.Enabled = btnKur.Enabled = true; }
        }
    }
}
