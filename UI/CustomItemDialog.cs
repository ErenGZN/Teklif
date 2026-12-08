using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>
    /// Özel ürün ekleme / düzenleme / silme penceresi. Ürünler listesinde olmayan bir ürün, tüm alanları elle girilerek teklife eklenir.
    /// Özel ürünler yalnızca o teklife aittir; Ürünler sekmesine kaydedilmez. Alanlar form türüne göre değişir (Kurumsal / Online / SSH).
    /// </summary>
    public class CustomItemDialog : Form
    {
        readonly CustomItem item;
        readonly bool isNew;
        TextBox txtKod, txtTanim, txtAcik, txtRenk, txtPrice, txtMal, txtIsc, txtQty;
        ComboBox cmbCat, cmbCur;
        PictureBox pic;
        string imgPath = "";
        public bool Deleted;

        // ------------------------------------------------------------ dış kullanım
        public static void AddNew(IWin32Window owner)
        {
            var it = new CustomItem { Cur = App.Currency, Discount = App.IsSsh ? 0.15 : 0 };
            using (var d = new CustomItemDialog(it, true))
                if (d.ShowDialog(owner) == DialogResult.OK)
                {
                    App.Offer.Custom.Add(it);
                    App.SaveOffer(); App.Raise("offer");
                }
        }

        public static void Edit(IWin32Window owner, CustomItem original)
        {
            var copy = original.Clone();
            using (var d = new CustomItemDialog(copy, false))
            {
                var r = d.ShowDialog(owner);
                int idx = App.Offer.Custom.FindIndex(c => c.Id == original.Id);
                if (d.Deleted)
                {
                    if (idx >= 0) App.Offer.Custom.RemoveAt(idx);
                    try { string fp = Paths.Res(original.ImagePath); if (!string.IsNullOrEmpty(fp) && fp.StartsWith(ImgDir, StringComparison.OrdinalIgnoreCase)) File.Delete(fp); } catch { }
                    App.SaveOffer(); App.Raise("offer");
                }
                else if (r == DialogResult.OK && idx >= 0)
                {
                    App.Offer.Custom[idx] = copy;
                    App.SaveOffer(); App.Raise("offer");
                }
            }
        }

        static string ImgDir => Path.Combine(Paths.Dir, "CustomImages");

        // ------------------------------------------------------------ pencere
        CustomItemDialog(CustomItem item, bool isNew)
        {
            this.item = item; this.isNew = isNew;
            Text = isNew ? "Özel Ürün Ekle" : "Özel Ürünü Düzenle";
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScroll = true;
            imgPath = item.ImagePath ?? "";

            int y = 14;
            Func<string, Control, int, Control> row = (label, ctl, h) =>
            {
                Controls.Add(new Label { Text = label, AutoSize = false, Size = new Size(205, 24), Location = new Point(16, y + 3), Font = Theme.UIBold });
                ctl.Location = new Point(228, y); ctl.Width = 300; if (h > 0) ctl.Height = h;
                Controls.Add(ctl); y += (h > 0 ? h : 26) + 10; return ctl;
            };
            Func<string, TextBox> tb = text => new TextBox { Text = text ?? "" };
            Func<double, string> n2 = v => v == 0 ? "" : v.ToString("0.####", U.TR);

            txtKod = (TextBox)row("Ürün kodu", tb(item.Kod2), 0);
            txtTanim = (TextBox)row(App.IsOnline ? "Ürün tanımı / açıklama" : "Ürün tanımı", tb(item.Tanim), 0);
            if (App.IsKurumsal) txtAcik = (TextBox)row("Açıklama", new TextBox { Text = item.Aciklama ?? "", Multiline = true, ScrollBars = ScrollBars.Vertical }, 58);
            if (App.IsOnline) txtRenk = (TextBox)row("Renk", tb(item.Renk), 0);
            if (App.IsKurumsal)
            {
                cmbCat = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
                cmbCat.Items.Add("(kategori yok — oran uygulanmaz)");
                foreach (var c in App.Settings.Categories) cmbCat.Items.Add(c.Key + "  —  " + c.Name);
                int ci = App.Settings.Categories.FindIndex(c => string.Equals(c.Key, item.Kategori, StringComparison.OrdinalIgnoreCase));
                cmbCat.SelectedIndex = ci + 1;
                row("Kategori (faaliyet/nakliye/montaj oranı için)", cmbCat, 0);
            }
            cmbCur = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cmbCur.Items.AddRange(new object[] { "₺-TL", "$-Dolar", "€-Euro" });
            cmbCur.SelectedItem = U.CurDisplay(item.Cur ?? "TL");
            row("Fiyat ve maliyetlerin para birimi", cmbCur, 0);
            string priceLabel = App.IsKurumsal ? "Liste birim fiyatı (KDV hariç)" : App.IsOnline ? "Satış fiyatı (KDV dahil)" : "Birim fiyat (boş = otomatik hesapla)";
            txtPrice = (TextBox)row(priceLabel, tb(n2(item.Price)), 0);
            txtMal = (TextBox)row("Malzeme maliyeti (birim)", tb(n2(item.Mal)), 0);
            txtIsc = (TextBox)row("İşçilik maliyeti (birim)", tb(n2(item.Isc)), 0);
            txtQty = (TextBox)row("Adet", tb(item.Qty.ToString("0.##", U.TR)), 0);

            // görsel
            Controls.Add(new Label { Text = "Görsel (isteğe bağlı)", AutoSize = false, Size = new Size(205, 24), Location = new Point(16, y + 3), Font = Theme.UIBold });
            pic = new PictureBox { Location = new Point(228, y), Size = new Size(130, 96), SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle, Tag = "keep", BackColor = Color.White };
            Controls.Add(pic);
            var bPick = Theme.MakeButton("Görsel seç...", (s, e) => PickImage(), true, 150); bPick.Location = new Point(368, y);
            var bClear = Theme.MakeButton("Görseli kaldır", (s, e) => { imgPath = ""; ShowImage(); }, true, 150); bClear.Location = new Point(368, y + 44);
            Controls.AddRange(new Control[] { bPick, bClear });
            ShowImage();
            y += 112;

            var ok = Theme.MakeButton("✔ Kaydet", (s, e) => OnOk(), false, 120); ok.Location = new Point(228, y);
            var cancel = Theme.MakeButton("İptal", (s, e) => { DialogResult = DialogResult.Cancel; Close(); }, true, 90); cancel.Location = new Point(358, y);
            Controls.AddRange(new Control[] { ok, cancel });
            if (!isNew)
            {
                var del = Theme.MakeButton("🗑 Sil", (s, e) =>
                {
                    if (MessageBox.Show("Bu özel ürün tekliften silinsin mi?", "Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                    Deleted = true; DialogResult = DialogResult.Abort; Close();
                }, true, 90);
                del.Location = new Point(16, y); Controls.Add(del);
            }
            AcceptButton = null; CancelButton = cancel;
            y += 56;
            var wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(560, Math.Min(y, wa.Height - 80));
            Theme.Apply(this);
        }

        void ShowImage()
        {
            try
            {
                if (pic.Image != null) { var old = pic.Image; pic.Image = null; old.Dispose(); }
                string full = Paths.Res(imgPath);
                if (!string.IsNullOrEmpty(full) && File.Exists(full))
                    using (var ms = new MemoryStream(File.ReadAllBytes(full))) pic.Image = new Bitmap(Image.FromStream(ms));
            }
            catch { }
        }

        void PickImage()
        {
            using (var d = new OpenFileDialog { Filter = "Görseller (PNG, JPG)|*.png;*.jpg;*.jpeg" })
                if (d.ShowDialog(this) == DialogResult.OK) { imgPath = d.FileName; ShowImage(); }
        }

        static double Num(TextBox t)
        {
            double v;
            return t != null && U.TryNum((t.Text ?? "").Trim(), out v) ? v : 0;
        }

        void OnOk()
        {
            if (string.IsNullOrWhiteSpace(txtKod.Text) && string.IsNullOrWhiteSpace(txtTanim.Text))
            { MessageBox.Show("Lütfen en az ürün kodu veya ürün tanımı girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            double q = Num(txtQty); if (q <= 0) q = 1;

            item.Kod2 = txtKod.Text.Trim(); item.Tanim = txtTanim.Text.Trim();
            if (txtAcik != null) item.Aciklama = txtAcik.Text.Trim();
            if (txtRenk != null) item.Renk = txtRenk.Text.Trim();
            if (cmbCat != null) item.Kategori = cmbCat.SelectedIndex <= 0 ? "" : App.Settings.Categories[cmbCat.SelectedIndex - 1].Key;
            item.Cur = U.CurFromDisplay((string)cmbCur.SelectedItem);
            item.Price = Num(txtPrice); item.Mal = Num(txtMal); item.Isc = Num(txtIsc); item.Qty = q;

            // görsel: uygulama klasörüne kopyalanır (özgün dosya silinse de teklif bozulmaz)
            try
            {
                if (string.IsNullOrEmpty(imgPath)) item.ImagePath = "";
                else if (Path.IsPathRooted(imgPath) && !imgPath.StartsWith(ImgDir, StringComparison.OrdinalIgnoreCase))
                {
                    Directory.CreateDirectory(ImgDir);
                    string fname = item.Id + Path.GetExtension(imgPath).ToLowerInvariant();
                    File.Copy(imgPath, Path.Combine(ImgDir, fname), true);
                    item.ImagePath = "CustomImages/" + fname;       // göreli yol: başka bilgisayarlarda da çalışır
                }
                else item.ImagePath = imgPath;
            }
            catch (Exception ex) { MessageBox.Show("Görsel kopyalanamadı: " + ex.Message, "Uyarı"); }
            DialogResult = DialogResult.OK; Close();
        }
    }
}
