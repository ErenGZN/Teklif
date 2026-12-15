using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>
    /// Teklif sekmesi: PDF ve Excel ile aynı çizim motorunu kullanır (ekran = PDF görünümü).
    /// Sol: yazdırılan alan (B–K). Sağ: dahili maliyet sütunları (PDF'e girmez). Hücrelere tıklayarak düzenlenir.
    /// </summary>
    public class OfferView : UserControl
    {
        SheetCanvas canvas;
        Button btnImgEdit, btnImgReset;
        NumericUpDown numBulk;
        bool imgEdit;
        /// <summary>Kurumsal formda "Proje Adı", Online ve SSH formlarında "Firma Adı" zorunludur.</summary>
        static string NameLabel => App.IsKurumsal ? "Proje Adı" : "Firma Adı";
        Label lblInfo;
        CheckBox chkNoLines;
        bool syncing;

        public OfferView()
        {
            Dock = DockStyle.Fill;
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 6, 8, 4), Tag = "panel" };
            bar.Controls.Add(Theme.MakeButton("💾  Teklifi Kaydet", (s, e) => SaveOffer()));
            bar.Controls.Add(Theme.MakeButton("➕  Özel Ürün Ekle", (s, e) => CustomItemDialog.AddNew(this)));
            bar.Controls.Add(Theme.MakeButton("📄  PDF'e Kaydet", async (s, e) => await Do(() => OfferExport.Pdf(SheetModel.FromLive()), "PDF"), true));
            bar.Controls.Add(Theme.MakeButton("📊  Excel'e Aktar", async (s, e) => await Do(() => OfferExport.Excel(SheetModel.FromLive()), "Excel"), true));
            bar.Controls.Add(Theme.MakeButton("🖼  Görselleri Kaydet", (s, e) => SaveImages(), true));
            bar.Controls.Add(Theme.MakeButton("📥  Dökümanları İndir", (s, e) => SaveDocs(), true));
            bar.Controls.Add(Theme.MakeButton("🎞  Alt Görseller", (s, e) => EditFooter(), true));
            // Logo/Görsel Düzenle ve Düzenlemeyi Bitir aynı düğmedir: aynı konumda metni değişir
            btnImgEdit = Theme.MakeButton("🖼  Logo/Görsel Düzenle", (s, e) => ToggleImgEdit(), true);
            bar.Controls.Add(btnImgEdit);
            btnImgReset = Theme.MakeButton("↺  Konumları Sıfırla", (s, e) => { if (MessageBox.Show("Tüm logo ve görsellerin konum/boyut düzenlemeleri varsayılana dönsün mü?", "Sıfırla", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) canvas.ResetImagePositions(); }, true);
            btnImgReset.Visible = false;
            bar.Controls.Add(btnImgReset);
            bar.Controls.Add(Theme.MakeButton("🗑  Temizle", (s, e) => ClearAll(), true));
            // Toplu iskonto: girilen oran tüm ürün satırlarının iskontosunu doldurur; sonrasında satırlar tek tek yine değiştirilebilir
            bar.Controls.Add(new Label { Text = App.IsSsh ? "Toplu bayi iskontosu %" : "Toplu iskonto %", AutoSize = true, Margin = new Padding(14, 9, 4, 0), Font = Theme.UIBold });
            numBulk = new NumericUpDown { DecimalPlaces = 2, Minimum = 0, Maximum = 100, Width = 72, Margin = new Padding(0, 6, 6, 0), Value = (decimal)Math.Max(0, Math.Min(100, App.Offer.BulkDiscount * 100)) };
            bar.Controls.Add(numBulk);
            bar.Controls.Add(Theme.MakeButton("Tümüne Uygula", (s, e) => ApplyBulkDiscount(), true));
            chkNoLines = new CheckBox { Text = "Çizgileri kaldır", AutoSize = true, Margin = new Padding(8, 9, 0, 0), Checked = App.Offer.HideBorders };
            chkNoLines.CheckedChanged += (s, e) =>
            {
                if (syncing) return;
                App.Offer.HideBorders = chkNoLines.Checked; App.SaveOffer(); App.Raise("offer");
            };
            bar.Controls.Add(chkNoLines);
            lblInfo = new Label { AutoSize = true, Margin = new Padding(12, 10, 0, 0), Tag = "sub" };
            bar.Controls.Add(lblInfo);

            canvas = new SheetCanvas();
            canvas.Edited += Canvas_Edited;
            canvas.FooterClicked += EditFooter;
            canvas.CustomClicked += idx => EditCustom(idx);
            Controls.Add(canvas);
            Controls.Add(bar);

            App.Changed += OnChanged;
            Disposed += (s, e) => App.Changed -= OnChanged;
            Theme.Apply(this);
            Refresh_();
        }

        void OnChanged(string why)
        {
            if (IsDisposed) return;
            if (why == "theme") { Theme.Apply(this); canvas.Redraw(); return; }
            if (why == "offer" || why == "currency" || why == "rates" || why == "settings" || why.StartsWith("data:")) Refresh_();
        }

        void Refresh_()
        {
            SheetRenderer.ClearImageCache();
            syncing = true; chkNoLines.Checked = App.Offer.HideBorders; syncing = false;
            canvas.SetModel(SheetModel.FromLive(), true, true);
            string ed = App.Offer.EditingId == null ? "" : "   |   ✏ Kayıtlı teklif düzenleniyor";
            lblInfo.Text = "Sol: yazdırılan alan   |   Sağ koyu başlıklı: dahili maliyet (PDF'e girmez)   |   Hücreye tıklayarak düzenleyin" + ed;
        }

        void Canvas_Edited(string id, string text)
        {
            var o = App.Offer; var set = App.Settings;
            var m = SheetModel.FromLive();
            double d;
            Func<string, double> pct = t => U.TryNum((t ?? "").Replace("%", "").Trim(), out d) ? Math.Max(0, d) / 100.0 : 0;
            if (id.StartsWith("f:"))
            {
                switch (id)
                {
                    case "f:proj": o.ProjeAdi = text; break;
                    case "f:no": o.ProjeNo = text; break;
                    case "f:cust": o.Musteri = text; break;
                    case "f:auth": o.Yetkili = text; break;
                    case "f:tel": o.MusteriTel = text; break;
                    case "f:mail": o.MusteriEposta = text; break;
                    case "f:sales": o.SatisYoneticisi = text; break;
                }
            }
            else if (id == "note") o.Notes[App.Currency] = text;     // not metni seçili kura özel saklanır
            else if (id == "report") o.Report = text;
            else if (id == "sshdisc") o.SshDiscount = Math.Min(1, pct(text));
            else if (id == "sshkdv") { set.Kdv = pct(text); App.SaveSettings(); }
            else if (id == "yon") { set.Faaliyet = pct(text); App.SaveSettings(); }
            else if (id == "nak") { set.Nakliye = pct(text); App.SaveSettings(); }
            else if (id == "mon") { set.Montaj = pct(text); App.SaveSettings(); }
            else
            {
                string[] p = id.Split(':'); int i;
                if (p.Length == 2 && int.TryParse(p[1], out i) && i >= 0 && i < m.Lines.Count)
                {
                    var ln = m.Lines[i];
                    LineData st = !string.IsNullOrEmpty(ln.CustomId) ? (LineData)o.Custom.FirstOrDefault(c => c.Id == ln.CustomId) : o.Lines[ln.Kod].Get(ln.GrupIdx);
                    if (st == null) return;     // aynı ürünün farklı grup satırları ayrı veri tutar
                    if (p[0] == "q") st.Qty = U.TryNum(text, out d) && d >= 0 ? d : 1;
                    else if (p[0] == "m") st.Material = text;
                    else if (p[0] == "g") st.ProductGroup = text;
                    else if (p[0] == "d" || p[0] == "x") st.Discount = Math.Min(1, pct(text));
                }
            }
            App.SaveOffer();
            App.Raise("offer");     // Ürünler/Teklif 2 vb. de yenilenir
        }

        // ------------------------------------------------------------------ komutlar
        void SaveOffer()
        {
            var m = SheetModel.FromLive();
            if (m.Lines.Count == 0) { MessageBox.Show("Kaydedilecek ürün yok. Önce Ürünler sekmesinden ürün seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (string.IsNullOrWhiteSpace(m.ProjeAdi)) { MessageBox.Show("Lütfen önce " + NameLabel + " girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            string id = null;
            if (App.Offer.EditingId != null && Archive.Items.Any(x => x.Id == App.Offer.EditingId))
            {
                var r = MessageBox.Show("Bu teklif Tekliflerim'den düzenleniyor.\n\nEvet: mevcut kaydın üzerine yaz\nHayır: yeni teklif olarak kaydet", "Teklifi Kaydet", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.Yes) id = App.Offer.EditingId;
            }
            var so = Archive.SaveLive(id);
            App.Offer.EditingId = so.Id; App.SaveOffer();
            App.Raise("archive");
            MessageBox.Show("Teklif kaydedildi (" + so.UpdatedAt.ToString("dd.MM.yyyy HH:mm") + "). Tekliflerim sekmesinden görebilirsiniz.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Refresh_();
        }

        async System.Threading.Tasks.Task Do(Func<string> job, string what)
        {
            var m = SheetModel.FromLive();
            if (string.IsNullOrWhiteSpace(m.ProjeAdi)) { MessageBox.Show(NameLabel + " boş. Dosya adı oluşturulamadı!", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            try
            {
                Cursor = Cursors.WaitCursor;
                await ImageService.PrefetchAsync(m.Lines.Select(x => x.Kod));
                SheetRenderer.ClearImageCache();
                string path = job();
                Cursor = Cursors.Default;
                MessageBox.Show(what + " masaüstüne kaydedildi:\n" + path, "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex) { Cursor = Cursors.Default; MessageBox.Show(what + " oluşturulamadı: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        async void SaveImages()
        {
            var m = SheetModel.FromLive();
            if (m.Lines.Count == 0) { MessageBox.Show("Teklifte ürün yok.", "Uyarı"); return; }
            try
            {
                Cursor = Cursors.WaitCursor;
                await ImageService.PrefetchAsync(m.Lines.Select(x => x.Kod));
                var r = OfferExport.Images(m).Split('|');
                Cursor = Cursors.Default;
                MessageBox.Show(r[1] + " ürün görseli masaüstündeki klasöre kaydedildi:\n" + r[0], "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Process.Start(new ProcessStartInfo(r[0]) { UseShellExecute = true });
            }
            catch (Exception ex) { Cursor = Cursors.Default; MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        /// <summary>Özel ürün satırına (kod/tanım alanı) tıklayınca düzenleme/silme penceresi açılır.</summary>
        void EditCustom(int idx)
        {
            var m = SheetModel.FromLive();
            if (idx < 0 || idx >= m.Lines.Count) return;
            string id = m.Lines[idx].CustomId;
            var item = App.Offer.Custom.FirstOrDefault(c => c.Id == id);
            if (item != null) CustomItemDialog.Edit(this, item);
        }

        async void SaveDocs()
        {
            var m = SheetModel.FromLive();
            if (m.Lines.Count == 0) { MessageBox.Show("Teklifte ürün yok.", "Uyarı"); return; }
            if (string.IsNullOrWhiteSpace(App.Settings.DocBaseUrl)) { MessageBox.Show("Döküman linki ayarlanmamış (Ayarlar > Genel > Döküman linki).", "Uyarı"); return; }
            try
            {
                Cursor = Cursors.WaitCursor;
                string r = await OfferExport.Docs(m);
                Cursor = Cursors.Default;
                var parts = r.Split('|');
                MessageBox.Show(parts[1] + " benzersiz döküman (" + parts[3] + " ürün için) masaüstündeki klasöre kaydedildi" + (parts[2] != "0" ? "\n(" + parts[2] + " dökümanı bulunamadı)" : "") + ":\n" + parts[0], "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (parts[1] != "0") System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(parts[0]) { UseShellExecute = true });
            }
            catch (Exception ex) { Cursor = Cursors.Default; MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        void ToggleImgEdit()
        {
            imgEdit = !imgEdit;
            canvas.ImageEdit = imgEdit;
            btnImgEdit.Text = imgEdit ? "✔  Düzenlemeyi Bitir" : "🖼  Logo/Görsel Düzenle";
            btnImgReset.Visible = imgEdit;
            btnImgEdit.PerformLayout();
        }

        /// <summary>Toplu iskonto: tekliftekilerin (özel ürünler dahil) tüm satırlarının iskonto oranını girilen orana ayarlar.</summary>
        void ApplyBulkDiscount()
        {
            double d = (double)numBulk.Value / 100.0;
            var m = SheetModel.FromLive();
            if (m.Lines.Count == 0) { MessageBox.Show("Teklifte ürün yok. Önce Ürünler sekmesinden ürün seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            bool differs = m.Lines.Any(l => Math.Abs(l.Discount - d) > 0.00001 && l.Discount > 0);
            if (differs && MessageBox.Show("Tek tek girdiğiniz iskontolar da %" + (d * 100).ToString("0.##", U.TR) + " olarak değiştirilecek. Devam edilsin mi?",
                "Toplu iskonto", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            foreach (var kv in App.Offer.Lines.Where(x => x.Value.Selected))
                foreach (int g in (App.IsKurumsal ? kv.Value.EffGroups() : new List<int> { 0 })) kv.Value.Get(g).Discount = d;
            foreach (var c in App.Offer.Custom) c.Discount = d;
            App.Offer.BulkDiscount = d;
            App.SaveOffer(); App.Raise("offer");
        }

        void EditFooter()
        {
            using (var d = new FooterDialog()) d.ShowDialog(this);
            App.Raise("settings");
        }

        void ClearAll()
        {
            if (MessageBox.Show("Teklif için seçilen tüm ürünler ve girilen bilgiler temizlensin mi?", "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            App.Offer.Lines.Clear(); App.Offer.Custom.Clear(); App.Offer.EditingId = null;
            App.Offer.ProjeAdi = App.Offer.ProjeNo = App.Offer.Musteri = App.Offer.Yetkili = App.Offer.MusteriTel = App.Offer.MusteriEposta = "";
            App.Offer.Notes.Clear(); App.Offer.Report = ""; App.Offer.SshDiscount = 0;
            App.SaveOffer(); App.Raise("offer");
        }
    }

    /// <summary>Teklifin altındaki görsel/ikon şeridini düzenler: ekle, sil, sırala.</summary>
    public class FooterDialog : Form
    {
        ListBox list;
        public FooterDialog()
        {
            Text = "Alt Görseller ve İkonlar"; Size = new Size(640, 420); StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
            list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            Fill();
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(8) };
            bar.Controls.Add(Theme.MakeButton("➕ Ekle", (s, e) =>
            {
                using (var o = new OpenFileDialog { Filter = "Görseller|*.png;*.jpg;*.jpeg", Multiselect = true })
                    if (o.ShowDialog() == DialogResult.OK) { foreach (var f in o.FileNames) App.Settings.FooterImages.Add(Paths.Import(f)); Save(); }
            }));
            bar.Controls.Add(Theme.MakeButton("➖ Sil", (s, e) => { if (list.SelectedIndex >= 0) { App.Settings.FooterImages.RemoveAt(list.SelectedIndex); Save(); } }, true));
            bar.Controls.Add(Theme.MakeButton("▲ Yukarı", (s, e) => Move(-1), true));
            bar.Controls.Add(Theme.MakeButton("▼ Aşağı", (s, e) => Move(1), true));
            Controls.Add(list); Controls.Add(bar);
            Controls.Add(new Label { Dock = DockStyle.Top, Height = 34, Text = "  Teklifin hemen altında soldan sağa bu sırayla görünür (PNG/JPG).", Padding = new Padding(0, 8, 0, 0), Tag = "sub" });
            Theme.Apply(this);
        }
        void Fill() { int i = list.SelectedIndex; list.Items.Clear(); foreach (var f in App.Settings.FooterImages) list.Items.Add(f); if (i >= 0 && i < list.Items.Count) list.SelectedIndex = i; }
        void Save() { App.SaveSettings(); SheetRenderer.ClearImageCache(); Fill(); }
        void Move(int d)
        {
            int i = list.SelectedIndex, j = i + d; var l = App.Settings.FooterImages;
            if (i < 0 || j < 0 || j >= l.Count) return;
            var t = l[i]; l[i] = l[j]; l[j] = t; Save(); list.SelectedIndex = j;
        }
    }
}
