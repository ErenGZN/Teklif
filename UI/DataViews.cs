using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>
    /// Gizli sekmeler (Maliyet, Maliyetler, Çalışma Dosyası) için ortak sanal tablo.
    /// Veriler bellekte hazırdır; sadece "Veri Güncelle" butonu veya zamanlanmış görev ile güncellenir.
    /// </summary>
    public class DataTableView : UserControl
    {
        readonly string job;
        DataGridView grid;
        TextBox txtSearch;
        Label lblStatus;
        Button btnUpdate; Button bCols;
        List<int> view = new List<int>();
        string[] headers = new string[0];

        public DataTableView(string job)
        {
            this.job = job;
            Dock = DockStyle.Fill;

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 8, 4) };
            top.Controls.Add(new Label { Text = SyncService.JobTitle(job), Font = Theme.Title, AutoSize = true, Margin = new Padding(0, 0, 16, 0) });
            top.Controls.Add(new Label { Text = "Ara", AutoSize = true, Margin = new Padding(4, 8, 2, 0), Font = Theme.UIBold });
            txtSearch = new TextBox { Width = 200, Margin = new Padding(2, 5, 8, 0) };
            txtSearch.TextChanged += (s, e) => RebuildView();
            top.Controls.Add(txtSearch);
            btnUpdate = Theme.MakeButton("⟳ Veri Güncelle", async (s, e) => await RunUpdate());
            top.Controls.Add(btnUpdate);
            bCols = Theme.MakeButton("⚙ Sütun Ayarları", (s, e) => new SourceConfigDialog(job).ShowDialog(this), true); bCols.Visible = App.Unlocked; top.Controls.Add(bCols);

            lblStatus = new Label { Dock = DockStyle.Bottom, Height = 24, Padding = new Padding(8, 4, 0, 0), Tag = "sub" };
            grid = new DataGridView
            {
                Dock = DockStyle.Fill, VirtualMode = true, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, ColumnHeadersHeight = 40, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect
            };
            grid.RowTemplate.Height = 24;
            Theme.DoubleBuffer(grid);
            grid.CellValueNeeded += Grid_CellValueNeeded;

            Controls.Add(grid); Controls.Add(lblStatus); Controls.Add(top);
            App.Changed += OnChanged;
            Disposed += (s, e) => App.Changed -= OnChanged;
            Theme.Apply(this);
            Reload();
        }

        void OnChanged(string why)
        {
            if (IsDisposed) return;
            if (why == "data:" + job || why == "settings" || why == "data:Maliyetler") Reload();
            else if (why == "lock") bCols.Visible = App.Unlocked;
            else if (why == "theme") Theme.Apply(this);
        }

        void Reload()
        {
            grid.Columns.Clear();
            var cfg = App.Settings.Src(job);
            var heads = new List<string>();
            if (job == "Maliyet") heads.AddRange(cfg.Columns.Select(c => c.Title));
            else if (job == "Maliyetler")
            {
                heads.AddRange(Store.Maliyetler.Headers.Length == cfg.Columns.Count ? Store.Maliyetler.Headers : cfg.Columns.Select(c => c.Title).ToArray());
                heads.Add("Malzeme (M)"); heads.Add("İşçilik (N)");
            }
            else
            {
                heads.AddRange(Store.Calisma.Headers.Length == cfg.Columns.Count ? Store.Calisma.Headers : cfg.Columns.Select(c => c.Title).ToArray());
                foreach (var g in App.Settings.Groups) { heads.Add(g.Title + " Malzeme"); heads.Add(g.Title + " İşçilik"); }
            }
            headers = heads.ToArray();
            for (int i = 0; i < headers.Length; i++)
            {
                var c = new DataGridViewTextBoxColumn { HeaderText = headers[i], Width = i < cfg.Columns.Count ? 120 : 110 };
                if (i >= cfg.Columns.Count) { c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; c.DefaultCellStyle.Format = "N2"; c.DefaultCellStyle.FormatProvider = U.TR; }
                grid.Columns.Add(c);
            }
            Theme.StyleGrid(grid);
            RebuildView();
        }

        int Total()
        {
            if (job == "Maliyet") return Store.Maliyet.Kod.Count;
            if (job == "Maliyetler") return Store.Maliyetler.Rows.Count;
            return Store.Calisma.Rows.Count;
        }

        string Cell(int row, int col)
        {
            var cfg = App.Settings.Src(job);
            int nCfg = cfg.Columns.Count;
            if (job == "Maliyet")
                return col == 0 ? Store.Maliyet.Kod[row] : (col == 1 ? Store.Maliyet.Mal[row] : Store.Maliyet.Isc[row]).ToString("N2", U.TR);
            if (job == "Maliyetler")
            {
                var r = Store.Maliyetler.Rows[row];
                if (col < nCfg) return col < r.Length ? r[col] : "";
                var l = col == nCfg ? Store.Maliyetler.M : Store.Maliyetler.N;
                return row < l.Count && l[row].HasValue ? l[row].Value.ToString("N2", U.TR) : "";
            }
            var cr = Store.Calisma.Rows[row];
            if (col < nCfg) return col < cr.Length ? cr[col] : "";
            if (row >= Store.Calisma.Vals.Count) return "";
            int k = col - nCfg;
            var v = Store.Calisma.Vals[row];
            return k < v.Length && v[k].HasValue ? v[k].Value.ToString("N2", U.TR) : "";
        }

        void RebuildView()
        {
            string q = txtSearch.Text.Trim();
            int n = Total();
            view = new List<int>(n);
            for (int i = 0; i < n; i++)
            {
                if (q != "")
                {
                    bool hit = false;
                    for (int c = 0; c < Math.Min(5, App.Settings.Src(job).Columns.Count) && !hit; c++)
                        hit = Cell(i, c).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hit) continue;
                }
                view.Add(i);
            }
            grid.RowCount = 0;
            grid.RowCount = view.Count;
            lblStatus.Text = "  " + view.Count.ToString("N0", U.TR) + " / " + n.ToString("N0", U.TR) + " kayıt";
        }

        void Grid_CellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= view.Count) return;
            try { e.Value = Cell(view[e.RowIndex], e.ColumnIndex); } catch { e.Value = ""; }
        }

        async System.Threading.Tasks.Task RunUpdate()
        {
            btnUpdate.Enabled = false;
            try
            {
                string res = await System.Threading.Tasks.Task.Run(() => SyncService.RunAsync(job, s => BeginInvoke(new Action(() => lblStatus.Text = "  " + s))));
                Reload();
                MessageBox.Show(res, "Güncelleme", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { btnUpdate.Enabled = true; }
        }
    }

    /// <summary>Kurlar sekmesi: A-D (Tarih, USD, EUR, GBP) + sağda tarihe göre kur sorgulama (Excel'deki H-K alanı).</summary>
    public class KurlarView : UserControl
    {
        DataGridView grid;
        Label lblStatus, lblResult;
        Button btnUpdate; Button bCols;
        DateTimePicker dtp;
        ComboBox cmb;

        public KurlarView()
        {
            Dock = DockStyle.Fill;
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 8, 4) };
            top.Controls.Add(new Label { Text = "Kurlar", Font = Theme.Title, AutoSize = true, Margin = new Padding(0, 0, 16, 0) });
            btnUpdate = Theme.MakeButton("⟳ Veri Güncelle", async (s, e) => await RunUpdate());
            top.Controls.Add(btnUpdate);
            bCols = Theme.MakeButton("⚙ Sütun Ayarları", (s, e) => new SourceConfigDialog("Kurlar").ShowDialog(this), true); bCols.Visible = App.Unlocked; top.Controls.Add(bCols);
            top.Controls.Add(new Label { Text = "   Tarihe göre kur:", AutoSize = true, Margin = new Padding(10, 8, 2, 0), Font = Theme.UIBold });
            dtp = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110, Margin = new Padding(2, 4, 2, 0), Value = DateTime.Today };
            cmb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70, Margin = new Padding(2, 4, 2, 0) };
            cmb.Items.AddRange(new object[] { "USD", "EUR", "GBP" }); cmb.SelectedIndex = 0;
            lblResult = new Label { AutoSize = true, Margin = new Padding(6, 8, 0, 0), Font = Theme.UIBold };
            dtp.ValueChanged += (s, e) => Lookup(); cmb.SelectedIndexChanged += (s, e) => Lookup();
            top.Controls.Add(dtp); top.Controls.Add(cmb); top.Controls.Add(lblResult);

            lblStatus = new Label { Dock = DockStyle.Bottom, Height = 24, Padding = new Padding(8, 4, 0, 0), Tag = "sub" };
            grid = new DataGridView
            {
                Dock = DockStyle.Fill, VirtualMode = true, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, ColumnHeadersHeight = 34, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect
            };
            grid.RowTemplate.Height = 24;
            Theme.DoubleBuffer(grid);
            grid.CellValueNeeded += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= Store.Kurlar.Count) return;
                var k = Store.Kurlar[e.RowIndex];
                e.Value = e.ColumnIndex == 0 ? k.Date.ToString("dd.MM.yyyy") : e.ColumnIndex == 1 ? k.Usd.ToString("N4", U.TR) : e.ColumnIndex == 2 ? k.Eur.ToString("N4", U.TR) : k.Gbp.ToString("N4", U.TR);
            };
            Controls.Add(grid); Controls.Add(lblStatus); Controls.Add(top);
            App.Changed += OnChanged;
            Disposed += (s, e) => App.Changed -= OnChanged;
            Theme.Apply(this);
            Reload();
        }

        void OnChanged(string why)
        {
            if (IsDisposed) return;
            if (why == "data:Kurlar" || why == "settings") Reload();
            else if (why == "lock") bCols.Visible = App.Unlocked;
            else if (why == "theme") Theme.Apply(this);
        }

       void Reload()
        {
            grid.Columns.Clear();
            var cfg = App.Settings.Src("Kurlar");
            foreach (var c in cfg.Columns) grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = c.Title, Width = 130, DefaultCellStyle = { Alignment = c.Key == "tarih" ? DataGridViewContentAlignment.MiddleLeft : DataGridViewContentAlignment.MiddleRight } });
            Theme.StyleGrid(grid);
            grid.RowCount = 0;
            grid.RowCount = Store.Kurlar.Count;
            
            if (grid.RowCount > 0)
            {
                BeginInvoke(new Action(() =>
                {
                    try
                    {
                        int target = Math.Max(0, grid.RowCount - 20);
                        if (!IsDisposed && grid.IsHandleCreated && target < grid.RowCount)
                        {
                            grid.FirstDisplayedScrollingRowIndex = target;
                        }
                    }
                    catch
                    {
                        // Grid henüz tamamen çizilmediyse veya yer yoksa hatayı yut
                    }
                }));
            }

            var last = Store.Kurlar.LastOrDefault();
            lblStatus.Text = "  " + Store.Kurlar.Count.ToString("N0", U.TR) + " kayıt" + (last == null ? "" : "   |   Son tarih: " + last.Date.ToString("dd.MM.yyyy"));
            Lookup();
        }

        void Lookup()
        {
            var k = Store.KurOn(dtp.Value.Date);
            if (k == null) { lblResult.Text = "Kur Bulunamadı"; return; }
            string c = (string)cmb.SelectedItem;
            double v = c == "USD" ? k.Usd : c == "EUR" ? k.Eur : k.Gbp;
            lblResult.Text = c + "/TRY = " + v.ToString("N4", U.TR);
        }

        async System.Threading.Tasks.Task RunUpdate()
        {
            btnUpdate.Enabled = false;
            try
            {
                string res = await System.Threading.Tasks.Task.Run(() => SyncService.RunAsync("Kurlar", s => BeginInvoke(new Action(() => lblStatus.Text = "  " + s))));
                Reload();
                MessageBox.Show(res, "Kurlar", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { btnUpdate.Enabled = true; }
        }
    }
}
