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
    /// Tekliflerim: kaydedilen tüm teklifler (kayıt anındaki fiyat, maliyet, iskonto ile). Bir teklife tıklayınca
    /// altta Teklif sayfasındaki görünümüyle açılır. Düzenle / Sil / PDF / Excel işlemleri buradan yapılır.
    /// </summary>
    public class SavedOffersView : UserControl
    {
        DataGridView grid;
        SheetCanvas preview;
        TextBox txtSearch;
        List<SavedOffer> view = new List<SavedOffer>();

        public SavedOffersView()
        {
            Dock = DockStyle.Fill;
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 6, 8, 4), Tag = "panel" };
            bar.Controls.Add(new Label { Text = "🔎 Ara", AutoSize = true, Margin = new Padding(0, 9, 4, 0), Font = Theme.UIBold });
            txtSearch = new TextBox { Width = 200, Margin = new Padding(0, 6, 10, 0) };
            txtSearch.TextChanged += (s, e) => Fill();
            bar.Controls.Add(txtSearch);
            bar.Controls.Add(Theme.MakeButton("✏  Düzenle (Teklife Aç)", (s, e) => Edit()));
            bar.Controls.Add(Theme.MakeButton("🗑  Sil", (s, e) => Delete(), true));
            bar.Controls.Add(Theme.MakeButton("📄  PDF", async (s, e) => await Export(true), true));
            bar.Controls.Add(Theme.MakeButton("📊  Excel", async (s, e) => await Export(false), true));

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 34, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
            };
            grid.RowTemplate.Height = 28;
            string[] heads = { "Kaydedilme Tarihi", "Proje Adı", "Proje No", "Müşteri", "Satış Yöneticisi", "Birim", "Kalem", "Genel Toplam", "Nihai Maliyet", "Kar" };
            float[] fw = { 15, 20, 9, 16, 14, 6, 6, 13, 13, 8 };
            for (int i = 0; i < heads.Length; i++) grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = heads[i], FillWeight = fw[i] });
            grid.SelectionChanged += (s, e) => ShowPreview();
            grid.CellDoubleClick += (s, e) => Edit();

            preview = new SheetCanvas();
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 200, Tag = "panel" };
            split.Panel1.Controls.Add(grid); split.Panel2.Controls.Add(preview);
            Controls.Add(split); Controls.Add(bar);

            App.Changed += OnChanged;
            Disposed += (s, e) => App.Changed -= OnChanged;
            Theme.Apply(this);
            Fill();
        }

        void OnChanged(string why)
        {
            if (IsDisposed) return;
            if (why == "archive") Fill();
            else if (why == "theme") { Theme.Apply(this); preview.Redraw(); }
        }

        SavedOffer Current => grid.CurrentRow != null && grid.CurrentRow.Index >= 0 && grid.CurrentRow.Index < view.Count ? view[grid.CurrentRow.Index] : null;

        void Fill()
        {
            string q = (txtSearch.Text ?? "").Trim();
            view = Archive.Items.Where(o => q == "" ||
                (o.Sheet.ProjeAdi + " " + o.Sheet.ProjeNo + " " + o.Sheet.Musteri + " " + o.Sheet.SatisYoneticisi).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderByDescending(o => o.Updated).ToList();
            grid.Rows.Clear();
            foreach (var o in view)
            {
                var m = o.Sheet;
                grid.Rows.Add(o.UpdatedAt.ToString("dd.MM.yyyy HH:mm"), m.ProjeAdi, m.ProjeNo, m.Musteri, m.SatisYoneticisi,
                    m.Cur == "TL" ? "₺" : m.Cur == "USD" ? "$" : "€", m.Lines.Count, m.Money(m.Genel), m.Money(m.Nihai), U.Pct(m.Kar));
            }
            if (view.Count > 0) grid.CurrentCell = grid.Rows[0].Cells[0];
            ShowPreview();
        }

        void ShowPreview()
        {
            var o = Current;
            if (o == null) { preview.SetModel(new SheetModel { Labels = SheetModel.FromLive().Labels }, false, true); return; }
            SheetRenderer.ClearImageCache();
            preview.SetModel(o.Sheet, false, true);    // kayıt anındaki değerler (salt okunur)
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
