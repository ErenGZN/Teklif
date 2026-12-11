using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>
    /// Tekliflerim: kaydedilen tüm teklifler (kayıt anındaki fiyat, maliyet, iskonto ile). Her teklife bir durum (Onaylandı, Beklemede...)
    /// atanır; durumlar renklendirilir ve filtrelenebilir. Durum listesi Ayarlar > Teklif Durumları'ndan düzenlenir.
    /// </summary>
    public class SavedOffersView : UserControl
    {
        DataGridView grid;
        SheetCanvas preview;
        TextBox txtSearch;
        ComboBox cmbStatus;
        List<SavedOffer> view = new List<SavedOffer>();
        bool loading;
        const string All = "Tümü", None = "(Durumsuz)";

        public SavedOffersView()
        {
            Dock = DockStyle.Fill;
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 6, 8, 4), Tag = "panel" };
            bar.Controls.Add(new Label { Text = "🔎 Ara", AutoSize = true, Margin = new Padding(0, 9, 4, 0), Font = Theme.UIBold });
            txtSearch = new TextBox { Width = 180, Margin = new Padding(0, 6, 10, 0) };
            txtSearch.TextChanged += (s, e) => { if (!loading) Fill(); };
            bar.Controls.Add(txtSearch);
            bar.Controls.Add(new Label { Text = "Durum", AutoSize = true, Margin = new Padding(0, 9, 4, 0), Font = Theme.UIBold });
            cmbStatus = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 6, 10, 0) };
            cmbStatus.SelectedIndexChanged += (s, e) => { if (!loading) Fill(); };
            bar.Controls.Add(cmbStatus);
            bar.Controls.Add(Theme.MakeButton("✏  Düzenle (Teklife Aç)", (s, e) => Edit()));
            bar.Controls.Add(Theme.MakeButton("🏷  Durum Ata", (s, e) => AssignStatus(), true));
            bar.Controls.Add(Theme.MakeButton("🗑  Sil", (s, e) => Delete(), true));
            bar.Controls.Add(Theme.MakeButton("📄  PDF", async (s, e) => await Export(true), true));
            bar.Controls.Add(Theme.MakeButton("📊  Excel", async (s, e) => await Export(false), true));
            bar.Controls.Add(Theme.MakeButton("📋  Liste Excel", (s, e) => ExportList(false), true));
            bar.Controls.Add(Theme.MakeButton("📋  Liste PDF", (s, e) => ExportList(true), true));
            bar.Controls.Add(Theme.MakeButton("✉  Mail Gönder", (s, e) => SendMail(), true));

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 34, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
            };
            grid.RowTemplate.Height = 28;
            string nameHead = App.IsKurumsal ? "Proje Adı" : "Firma Adı";
            string[] heads = { "Kaydedilme Tarihi", "Durum", nameHead, "Proje No", "Müşteri", "Satış Yöneticisi", "Birim", "Kalem", "Genel Toplam", "Nihai Maliyet", "Kar" };
            float[] fw = { 14, 11, 18, 8, 13, 13, 5, 6, 12, 12, 8 };
            for (int i = 0; i < heads.Length; i++) grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = heads[i], FillWeight = fw[i] });
            if (!App.IsKurumsal) { grid.Columns[3].Visible = false; grid.Columns[4].Visible = false; }   // proje no / müşteri sadece Kurumsal formda
            grid.SelectionChanged += (s, e) => ShowPreview();
            grid.CellDoubleClick += (s, e) => Edit();

            preview = new SheetCanvas();
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 210, Tag = "panel" };
            split.Panel1.Controls.Add(grid); split.Panel2.Controls.Add(preview);
            Controls.Add(split); Controls.Add(bar);

            App.Changed += OnChanged;
            Disposed += (s, e) => App.Changed -= OnChanged;
            Theme.Apply(this);
            FillStatusCombo();
            Fill();
        }

        void OnChanged(string why)
        {
            if (IsDisposed) return;
            if (why == "archive") { FillStatusCombo(); Fill(); }
            else if (why == "theme") { Theme.Apply(this); Fill(); preview.Redraw(); }
        }

        void FillStatusCombo()
        {
            loading = true;
            string cur = cmbStatus.SelectedItem as string ?? All;
            cmbStatus.Items.Clear();
            cmbStatus.Items.Add(All);
            foreach (var st in App.Settings.Statuses) cmbStatus.Items.Add(st.Name);
            cmbStatus.Items.Add(None);
            cmbStatus.SelectedItem = cmbStatus.Items.Contains(cur) ? cur : All;
            loading = false;
        }

        SavedOffer Current => grid.CurrentRow != null && grid.CurrentRow.Index >= 0 && grid.CurrentRow.Index < view.Count ? view[grid.CurrentRow.Index] : null;

        Color? StatusColor(string name)
        {
            var st = App.Settings.Statuses.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            if (st == null) return null;
            try { return ColorTranslator.FromHtml(st.Color); } catch { return null; }
        }

        void Fill()
        {
            string q = (txtSearch.Text ?? "").Trim();
            string f = cmbStatus.SelectedItem as string ?? All;
            Func<SavedOffer, bool> statusOk = o => f == All || (f == None ? string.IsNullOrEmpty(o.Status) : string.Equals(o.Status, f, StringComparison.OrdinalIgnoreCase));
            view = Archive.Items.Where(o => statusOk(o) && (q == "" ||
                (o.Sheet.ProjeAdi + " " + o.Sheet.ProjeNo + " " + o.Sheet.Musteri + " " + o.Sheet.SatisYoneticisi + " " + o.Status).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0))
                .OrderByDescending(o => o.Updated).ToList();
            grid.Rows.Clear();
            var p = Theme.P;
            foreach (var o in view)
            {
                var m = o.Sheet;
                int ri = grid.Rows.Add(o.UpdatedAt.ToString("dd.MM.yyyy HH:mm"), o.Status ?? "", m.ProjeAdi, m.ProjeNo, m.Musteri, m.SatisYoneticisi,
                    m.Cur == "TL" ? "₺" : m.Cur == "USD" ? "$" : "€", m.Lines.Count, m.Money(m.Genel), m.Money(m.Nihai), U.Pct(m.Kar));
                var c = StatusColor(o.Status);
                if (c.HasValue)
                {
                    var row = grid.Rows[ri];
                    row.DefaultCellStyle.BackColor = Theme.Blend(c.Value, p.Card, Theme.Dark ? 0.30f : 0.22f);      // satırın tamamı durum renginde
                    row.Cells[1].Style.BackColor = c.Value; row.Cells[1].Style.ForeColor = Color.White;
                    row.Cells[1].Style.Font = Theme.UIBold;
                }
            }
            if (view.Count > 0) grid.CurrentCell = grid.Rows[0].Cells[0];
            ShowPreview();
        }

        string[] Cells(SavedOffer o)
        {
            var m = o.Sheet;
            return new[] { o.UpdatedAt.ToString("dd.MM.yyyy HH:mm"), o.Status ?? "", m.ProjeAdi, m.ProjeNo, m.Musteri, m.SatisYoneticisi,
                m.Cur == "TL" ? "₺" : m.Cur == "USD" ? "$" : "€", m.Lines.Count.ToString(), m.Money(m.Genel), m.Money(m.Nihai), U.Pct(m.Kar) };
        }

        /// <summary>Listelenen (filtrelenmiş) tüm teklifleri, ekrandaki başlıklar ve durum renkleriyle Excel veya PDF'e aktarır.</summary>
        void ExportList(bool pdf)
        {
            if (view.Count == 0) { MessageBox.Show("Listede aktarılacak teklif yok.", "Bilgi"); return; }
            try
            {
                bool[] vis = { true, true, true, App.IsKurumsal, App.IsKurumsal, true, true, true, true, true, true };
                var cols = grid.Columns.Cast<DataGridViewColumn>().ToList();
                var idx = Enumerable.Range(0, cols.Count).Where(i => i < vis.Length && vis[i]).ToList();
                string[] heads = idx.Select(i => cols[i].HeaderText).ToArray();
                float[] weights = idx.Select(i => cols[i].FillWeight).ToArray();
                var rows = view.Select(o => { var c = Cells(o); return idx.Select(i => c[i]).ToArray(); }).ToList();
                var colors = view.Select(o => StatusColor(o.Status)).ToList();
                int statusCol = idx.IndexOf(1);
                int[] right = new[] { 7, 8, 9, 10 }.Select(i => idx.IndexOf(i)).Where(i => i >= 0).ToArray();
                string f = cmbStatus.SelectedItem as string ?? All, q = (txtSearch.Text ?? "").Trim();
                string info = DateTime.Now.ToString("dd.MM.yyyy HH:mm") + "  —  " + view.Count + " teklif" + (f != All ? "  —  Durum: " + f : "") + (q != "" ? "  —  Arama: " + q : "");
                string title = "Teklif Listesi — " + App.FormTitle(App.Form);
                string path = pdf ? OfferExport.ListPdf(title, info, heads, weights, rows, colors, statusCol, right)
                                  : OfferExport.ListExcel(title, info, heads, weights, rows, colors, statusCol, right);
                MessageBox.Show("Liste masaüstüne kaydedildi:\n" + path, "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex) { MessageBox.Show("Liste aktarılamadı: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        void SendMail()
        {
            var o = Current;
            if (o == null) { MessageBox.Show("Önce listeden bir teklif seçin.", "Bilgi"); return; }
            using (var d = new MailDialog(o)) d.ShowDialog(this);
        }

        void ShowPreview()
        {
            var o = Current;
            if (o == null) { preview.SetModel(new SheetModel { Form = App.Form, Labels = SheetModel.FromLive().Labels }, false, true); return; }
            SheetRenderer.ClearImageCache();
            preview.SetModel(o.Sheet, false, true);
        }

        void AssignStatus()
        {
            var o = Current; if (o == null) { MessageBox.Show("Önce listeden bir teklif seçin.", "Bilgi"); return; }
            var cm = new ContextMenuStrip { Font = new Font("Segoe UI", 10f) };
            foreach (var st in App.Settings.Statuses)
            {
                string name = st.Name;
                var it = new ToolStripMenuItem(name) { Checked = string.Equals(o.Status, name, StringComparison.OrdinalIgnoreCase) };
                var c = StatusColor(name); if (c.HasValue) it.ForeColor = c.Value;
                it.Click += (s, e) => SetStatus(o, name);
                cm.Items.Add(it);
            }
            if (cm.Items.Count > 0) cm.Items.Add(new ToolStripSeparator());
            var clear = new ToolStripMenuItem("— Durumu kaldır"); clear.Click += (s, e) => SetStatus(o, "");
            cm.Items.Add(clear);
            cm.Show(Cursor.Position);
        }

        void SetStatus(SavedOffer o, string name)
        {
            string id = o.Id;
            Archive.SetStatus(id, name);
            Fill();
            int idx = view.FindIndex(x => x.Id == id);
            if (idx >= 0) grid.CurrentCell = grid.Rows[idx].Cells[0];
        }

        void Edit()
        {
            var o = Current; if (o == null) return;
            if (App.Offer.Lines.Any(x => x.Value.Selected) &&
                MessageBox.Show("Teklif sekmesindeki mevcut çalışma, bu kayıtlı teklifle değiştirilecek. Devam edilsin mi?", "Düzenle", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Archive.LoadIntoLive(o);
            MessageBox.Show("Teklif, Teklif sekmesine yüklendi. Fiyatlar şu anki güncel verilerle hesaplanır; kaydederken mevcut kaydın üzerine yazabilirsiniz.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void Delete()
        {
            var o = Current; if (o == null) return;
            if (MessageBox.Show("'" + o.Sheet.ProjeAdi + "' teklifi silinsin mi? Bu işlem geri alınamaz.", "Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            if (App.Offer.EditingId == o.Id) { App.Offer.EditingId = null; App.SaveOffer(); }
            Archive.Delete(o.Id);
            Fill();
        }

        async System.Threading.Tasks.Task Export(bool pdf)
        {
            var o = Current; if (o == null) return;
            try
            {
                await ImageService.PrefetchAsync(o.Sheet.Lines.Select(x => x.Kod));
                SheetRenderer.ClearImageCache();
                string path = pdf ? OfferExport.Pdf(o.Sheet) : OfferExport.Excel(o.Sheet);
                MessageBox.Show("Masaüstüne kaydedildi:\n" + path, "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
}
