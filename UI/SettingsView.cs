using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    // ====================================================================
    //  Şifre diyaloğu
    // ====================================================================
    public class PasswordDialog : Form
    {
        TextBox txt;
        public PasswordDialog()
        {
            Text = "Ayarlar — Şifre"; FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false; MinimizeBox = false; ClientSize = new Size(340, 130); ShowInTaskbar = false;
            var l = new Label { Text = "Ayarlara girmek için şifreyi giriniz:", AutoSize = true, Location = new Point(16, 16) };
            txt = new TextBox { Location = new Point(16, 44), Width = 306, UseSystemPasswordChar = true };
            var ok = Theme.MakeButton("Giriş", null, false, 90); ok.Location = new Point(138, 84);
            var cancel = Theme.MakeButton("İptal", null, true, 90); cancel.Location = new Point(232, 84);
            ok.Click += (s, e) =>
            {
                if (App.Settings.CheckPassword(txt.Text)) { DialogResult = DialogResult.OK; Close(); }
                else { MessageBox.Show("Şifre hatalı.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); txt.SelectAll(); txt.Focus(); }
            };
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            AcceptButton = ok; CancelButton = cancel;
            Controls.AddRange(new Control[] { l, txt, ok, cancel });
            Theme.Apply(this);
        }
    }

    // ====================================================================
    //  Veri kaynağı ayar editörü (hem Ayarlar'da hem sekmelerdeki "Sütun Ayarları"nda kullanılır)
    // ====================================================================
    public class SourceConfigEditor : UserControl
    {
        readonly string name;
        ComboBox cmbFormat;
        TextBox txtUrl, txtSheet, txtRecord, txtHeaders;
        Label lblSheet, lblRecord, lblHead, lblStart, lblHint;
        NumericUpDown numHead, numStart;
        DataGridView grid;
        Button btnSave, btnPrev, btnSample;
        readonly List<string> letters = new List<string>(), paths = new List<string>();
        string curFormat = "excel";
        static readonly string[] Formats = { "excel", "xml", "json", "csv" };
        static readonly string[] FormatNames = { "Excel (.xlsx)", "XML", "JSON", "CSV" };

        public SourceConfigEditor(string name)
        {
            this.name = name;
            Dock = DockStyle.Fill;
            var cfg = App.Settings.Src(name);
            curFormat = Array.IndexOf(Formats, (cfg.Format ?? "excel").ToLowerInvariant()) >= 0 ? cfg.Format.ToLowerInvariant() : "excel";
            foreach (var c in cfg.Columns) { letters.Add(c.Letter ?? ""); paths.Add(c.Path ?? ""); }

            var top = new Panel { Dock = DockStyle.Top, Height = 262 };
            top.Controls.Add(new Label { Text = "Veri biçimi", AutoSize = true, Location = new Point(8, 8), Font = Theme.UIBold });
            cmbFormat = new ComboBox { Location = new Point(8, 30), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbFormat.Items.AddRange(FormatNames); cmbFormat.SelectedIndex = Array.IndexOf(Formats, curFormat);
            top.Controls.Add(cmbFormat);
            top.Controls.Add(new Label { Text = "Bağlantı (link veya dosya yolu)", AutoSize = true, Location = new Point(176, 8), Font = Theme.UIBold });
            txtUrl = new TextBox { Location = new Point(176, 30), Width = 590, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = cfg.Url };
            top.Controls.Add(txtUrl);

            lblSheet = new Label { Text = "Sayfa (sekme) adı — boşsa ilk sayfa", AutoSize = true, Location = new Point(8, 66), Font = Theme.UIBold };
            txtSheet = new TextBox { Location = new Point(8, 88), Width = 250, Text = cfg.Sheet };
            lblRecord = new Label { Text = "Kayıt yolu (kayıtları bulan yol)", AutoSize = true, Location = new Point(8, 66), Font = Theme.UIBold };
            txtRecord = new TextBox { Location = new Point(8, 88), Width = 380, Text = cfg.RecordPath };
            lblHead = new Label { Text = "Başlık satırı", AutoSize = true, Location = new Point(420, 66), Font = Theme.UIBold };
            numHead = new NumericUpDown { Location = new Point(420, 88), Width = 80, Minimum = 1, Maximum = 1000, Value = Math.Max(1, cfg.HeaderRow) };
            lblStart = new Label { Text = "Veri başlangıç satırı", AutoSize = true, Location = new Point(520, 66), Font = Theme.UIBold };
            numStart = new NumericUpDown { Location = new Point(520, 88), Width = 80, Minimum = 1, Maximum = 1000, Value = Math.Max(1, cfg.DataStartRow) };
            top.Controls.AddRange(new Control[] { lblSheet, txtSheet, lblRecord, txtRecord, lblHead, numHead, lblStart, numStart });

            top.Controls.Add(new Label { Text = "HTTP başlıkları (isteğe bağlı; her satırda \"Başlık: değer\", örn. Authorization: Bearer ...)", AutoSize = true, Location = new Point(8, 124), Font = Theme.UIBold });
            txtHeaders = new TextBox { Location = new Point(8, 146), Width = 758, Height = 44, Multiline = true, ScrollBars = ScrollBars.Vertical, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = (cfg.Headers ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n") };
            top.Controls.Add(txtHeaders);

            btnSave = Theme.MakeButton("💾 Kaydet", (s, e) => Save()); btnSave.Location = new Point(8, 198);
            btnPrev = Theme.MakeButton("🔍 Önizle (ilk kayıtlar)", async (s, e) => await Preview(), true); btnPrev.Location = new Point(120, 198);
            btnSample = Theme.MakeButton("📄 Örnek kayıt / yapı", async (s, e) => await Sample(), true); btnSample.Location = new Point(320, 198);
            top.Controls.AddRange(new Control[] { btnSave, btnPrev, btnSample });
            lblHint = new Label { AutoSize = false, Location = new Point(8, 236), Size = new Size(760, 24), Tag = "sub", Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            top.Controls.Add(lblHint);

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, ColumnHeadersHeight = 32,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing, SelectionMode = DataGridViewSelectionMode.CellSelect
            };
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Alan", ReadOnly = true, FillWeight = 22 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Başlık", FillWeight = 38 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Kaynak", FillWeight = 40 });
            for (int i = 0; i < cfg.Columns.Count; i++) grid.Rows.Add(cfg.Columns[i].Key, cfg.Columns[i].Title, "");
            Controls.Add(grid); Controls.Add(top);

            cmbFormat.SelectedIndexChanged += (s, e) => { CommitGrid(); curFormat = Formats[cmbFormat.SelectedIndex]; ShowGrid(); ApplyFormatUi(); };
            ShowGrid(); ApplyFormatUi();
            Theme.Apply(this);
        }

        bool PathMode => curFormat == "xml" || curFormat == "json";

        void ApplyFormatUi()
        {
            bool x = PathMode;
            lblSheet.Visible = txtSheet.Visible = curFormat == "excel";
            lblRecord.Visible = txtRecord.Visible = x;
            lblHead.Visible = numHead.Visible = lblStart.Visible = numStart.Visible = !x;
            grid.Columns[2].HeaderText = curFormat == "xml" ? "Alan yolu (XPath, kayda göre)" : curFormat == "json" ? "Alan yolu (örn. price.list)" : "Kaynak sütun harfi";
            lblHint.Text = curFormat == "xml" ? "XML: kayıt yolu örn. //Product — alan örn. Code, @id, Prices/Price[@type='list']. Ad alanı önekleri '_' ile yazılır (g:price → g_price)."
                : curFormat == "json" ? "JSON: kayıt yolu örn. data.products (boşsa kök dizi) — alan örn. code, price.list, tags[0]."
                : curFormat == "csv" ? "CSV: ayraç (; , sekme) ve Türkçe karakter kodlaması otomatik algılanır. Sütunlar Excel gibi harfle belirtilir."
                : "Excel: her alan için kaynak dosyadaki sütun harfi (örn. A, AB). Örn. Ürün kodu → A, Malzeme → AB, İşçilik → AC.";
        }

        /// <summary>Tablodaki değerleri geçerli moda göre (harf / yol) listeye yazar.</summary>
        void CommitGrid()
        {
            for (int i = 0; i < grid.Rows.Count && i < letters.Count; i++)
            {
                string v = Convert.ToString(grid.Rows[i].Cells[2].Value ?? "").Trim();
                if (PathMode) paths[i] = v; else letters[i] = v.ToUpperInvariant();
            }
        }

        void ShowGrid()
        {
            for (int i = 0; i < grid.Rows.Count && i < letters.Count; i++) grid.Rows[i].Cells[2].Value = PathMode ? paths[i] : letters[i];
        }

        SourceConfig Build()
        {
            CommitGrid();
            var src = App.Settings.Src(name);
            var c = new SourceConfig
            {
                Name = src.Name, Url = txtUrl.Text.Trim(), Sheet = txtSheet.Text.Trim(), Format = curFormat, RecordPath = txtRecord.Text.Trim(),
                Headers = txtHeaders.Text.Replace("\r\n", "\n"), HeaderRow = (int)numHead.Value, DataStartRow = (int)numStart.Value
            };
            for (int i = 0; i < src.Columns.Count; i++)
                c.Columns.Add(new ColMap { Key = src.Columns[i].Key, Title = Convert.ToString(grid.Rows[i].Cells[1].Value ?? ""), Letter = letters[i], Path = paths[i] });
            return c;
        }

        void Save()
        {
            var nc = Build();
            if (!PathMode)
                for (int i = 0; i < nc.Columns.Count; i++)
                    if (U.Col(nc.Columns[i].Letter) < 0) { MessageBox.Show("Geçersiz sütun harfi: '" + nc.Columns[i].Letter + "' (" + nc.Columns[i].Key + ")", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            var cfg = App.Settings.Src(name);
            cfg.Url = nc.Url; cfg.Sheet = nc.Sheet; cfg.Format = nc.Format; cfg.RecordPath = nc.RecordPath; cfg.Headers = nc.Headers;
            cfg.HeaderRow = nc.HeaderRow; cfg.DataStartRow = nc.DataStartRow;
            for (int i = 0; i < cfg.Columns.Count; i++) { cfg.Columns[i].Title = nc.Columns[i].Title; cfg.Columns[i].Letter = nc.Columns[i].Letter; cfg.Columns[i].Path = nc.Columns[i].Path; }
            Store.Hashes.Remove(name);      // bir sonraki güncellemede veri mutlaka yeniden okunur
            App.SaveSettings();
            App.Raise("settings");
            MessageBox.Show("Ayarlar kaydedildi. Değişiklik, sonraki \"Veri Güncelle\" / görev çalışmasında uygulanır.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        async System.Threading.Tasks.Task Preview()
        {
            btnPrev.Enabled = false;
            try
            {
                var nc = Build();
                var rows = await System.Threading.Tasks.Task.Run(() => SyncService.PreviewAsync(nc));
                using (var d = new GridDialog("Önizleme — ilk " + rows.Count + " kayıt (alan eşleşmeleriyle)", nc.Columns.Select(c => c.Title).ToArray(), rows)) d.ShowDialog(this);
            }
            catch (Exception ex) { MessageBox.Show("Önizleme alınamadı:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { btnPrev.Enabled = true; }
        }

        async System.Threading.Tasks.Task Sample()
        {
            btnSample.Enabled = false;
            try
            {
                var nc = Build();
                string t = await System.Threading.Tasks.Task.Run(() => SyncService.SampleAsync(nc));
                using (var d = new TextDialog("Örnek kayıt / kaynak yapısı", t)) d.ShowDialog(this);
            }
            catch (Exception ex) { MessageBox.Show("Örnek alınamadı:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { btnSample.Enabled = true; }
        }
    }

    public class TextDialog : Form
    {
        public TextDialog(string title, string text)
        {
            Text = title; Size = new Size(820, 560); StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
            var tb = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 9.5f), Text = text };
            Controls.Add(tb); Theme.Apply(this); tb.Select(0, 0);
        }
    }

    public class GridDialog : Form
    {
        public GridDialog(string title, string[] heads, List<string[]> rows)
        {
            Text = title; Size = new Size(1000, 560); StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
            var g = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, ColumnHeadersHeight = 34, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing };
            foreach (var h in heads) g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, Width = 140 });
            foreach (var r in rows) g.Rows.Add(r.Cast<object>().ToArray());
            Controls.Add(g); Theme.Apply(this);
        }
    }

    public class SourceConfigDialog : Form
    {
        public SourceConfigDialog(string name)
        {
            Text = SyncService.JobTitle(name) + " — Sütun ve Bağlantı Ayarları";
            StartPosition = FormStartPosition.CenterParent; Size = new Size(900, 600); ShowInTaskbar = false;
            Controls.Add(new SourceConfigEditor(name));
            Theme.Apply(this);
        }
    }

    // ====================================================================
    //  Ayarlar sayfası
    // ====================================================================
    public class SettingsView : UserControl
    {
        Panel host;
        List<Button> navBtns = new List<Button>();
        Label logBox;
        TextBox txtLog;

        public SettingsView()
        {
            Dock = DockStyle.Fill;
            var nav = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 200, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(8, 12, 8, 8), Tag = "panel" };
            host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
            Controls.Add(host); Controls.Add(nav);

            var nl = new List<string> { "🛠 Genel", "🎨 Görünüm", "🔗 Veri Kaynakları" };
            var pl = new List<Func<Control>> { PageGeneral, PageAppearance, PageSources };
            if (App.IsKurumsal) { nl.Add("🏷 Fiyat Grupları"); pl.Add(PageGroups); nl.Add("🗂 Kategoriler"); pl.Add(PageCategories); }
            if (App.IsSsh) { nl.Add("📐 Kabuller (Kar Aralıkları)"); pl.Add(PageRanges); }
            nl.Add("🌐 Teklif Metinleri"); pl.Add(PageLabels);
            nl.Add("🖼 Görseller"); pl.Add(PageImages);
            nl.Add("✉ E-posta"); pl.Add(PageMail);
            nl.Add("👥 Kişiler"); pl.Add(PagePeople);
            nl.Add("🏷 Teklif Durumları"); pl.Add(PageStatuses);
            nl.Add("⏰ Görevler"); pl.Add(PageTasks);
            nl.Add("🏢 Görev Ofisleri"); pl.Add(() => new OfficeView());
            string[] names = nl.ToArray();
            Func<Control>[] pages = pl.ToArray();
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var b = Theme.MakeButton(names[i], (s, e) => ShowPage(idx, pages), true, 182);
                b.TextAlign = ContentAlignment.MiddleLeft; b.Margin = new Padding(0, 0, 0, 6);
                nav.Controls.Add(b); navBtns.Add(b);
            }
            pages_ = pages;
            ShowPage(0, pages);
            Theme.Apply(this);
        }

        Func<Control>[] pages_;

        void ShowPage(int i, Func<Control>[] pages)
        {
            host.Controls.Clear();
            var c = pages[i]();
            c.Dock = DockStyle.Fill;
            host.Controls.Add(c);
            Theme.Apply(host);
        }

        // ---------------------------------------------------------- yardımcılar
        DataGridView NewGrid(bool addRows)
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = addRows, AllowUserToDeleteRows = addRows, AllowUserToResizeRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, ColumnHeadersHeight = 32,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
            };
            g.RowTemplate.Height = 30;
            return g;
        }

        Panel Wrap(Control grid, Action save, string hint, params Button[] extra)
        {
            var p = new Panel();
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 0, 8) };
            bar.Controls.Add(Theme.MakeButton("💾 Kaydet", (s, e) => save()));
            foreach (var b in extra) bar.Controls.Add(b);
            bar.Controls.Add(new Label { Text = hint, AutoSize = true, Margin = new Padding(12, 9, 0, 0), Tag = "sub" });
            p.Controls.Add(grid); p.Controls.Add(bar);
            return p;
        }

        // ---------------------------------------------------------- GENEL
        Control PageGeneral()
        {
            var s = App.Settings;
            var p = new Panel { AutoScroll = true };
            int y = 8;
            var fields = new Dictionary<string, Control>();

            Action<string, string, string, bool> text = (key, label, val, multi) =>
            {
                p.Controls.Add(new Label { Text = label, AutoSize = true, Location = new Point(8, y + 4), Font = Theme.UIBold });
                var t = new TextBox { Location = new Point(400, y), Width = 480, Text = val };
                if (multi) { t.Multiline = true; t.Height = 70; t.ScrollBars = ScrollBars.Vertical; y += 44; }
                p.Controls.Add(t); fields[key] = t; y += 34;
            };
            Action<string, string, string> file = (key, label, val) =>
            {
                p.Controls.Add(new Label { Text = label, AutoSize = true, Location = new Point(8, y + 4), Font = Theme.UIBold });
                var t = new TextBox { Location = new Point(400, y), Width = 390, Text = val };
                var b = Theme.MakeButton("...", (a, e) =>
                {
                    using (var d = new OpenFileDialog { Filter = "Görsel/İkon|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|Tümü|*.*" })
                        if (d.ShowDialog() == DialogResult.OK) t.Text = d.FileName;
                }, true, 40);
                b.Location = new Point(798, y - 2);
                p.Controls.Add(t); p.Controls.Add(b); fields[key] = t; y += 34;
            };

            text("AppName", "Uygulama adı", s.AppName, false);
            file("AppIcon", "Uygulama ikonu (.ico / .png)", s.AppIcon);
            file("LeftLogo", "Teklif sol logo", s.LeftLogo);
            file("RightLogo", "Teklif sağ logo", s.RightLogo);
            file("Watermark1", "Teklif silik ikon 1", s.Watermark1);
            file("Watermark2", "Teklif silik ikon 2", s.Watermark2);
            file("Watermark3", "Teklif silik ikon 3", s.Watermark3);
            text("WatermarkAlpha", "Silik ikon görünürlüğü (%)", s.WatermarkAlpha.ToString(), false);
            file("WideLogo", "Not üstü silik geniş logo", s.WideLogo);
            text("WideLogoAlpha", "Geniş logo görünürlüğü (%)", s.WideLogoAlpha.ToString(), false);
            text("PriceDecimals", "Teklifte fiyat ondalık basamağı (0 = Excel gibi)", s.PriceDecimals.ToString(), false);
            text("CompanyText", "Teklif üst orta adres/bilgi metni", s.CompanyText.Replace("\n", "\r\n"), true);
            text("ImageBaseUrl", "Ürün görseli linki (başlangıç)", s.ImageBaseUrl, false);
            text("ImageSuffix", "Ürün görseli uzantısı/eki (ör. .jpg veya -1.jpg)", s.ImageSuffix, false);
            text("DocBaseUrl", "Döküman linki (başlangıç)", s.DocBaseUrl, false);
            text("DocSuffix", "Döküman uzantısı (ör. .pdf)", s.DocSuffix, false);
            text("DocKeyLength", "Döküman anahtarı: ürün kodunun ilk kaç hanesi (0 = tamamı)", s.DocKeyLength.ToString(), false);
            if (App.IsSsh) text("FormCode", "Form kodu (teklif alt bilgisi)", s.FormCode, false);
            text("Kdv", "KDV oranı (%)", (s.Kdv * 100).ToString("0.##", U.TR), false);
            text("UpdateManifestUrl", "Sürüm güncelleme bağlantısı (JSON)", s.UpdateManifestUrl, false);

            p.Controls.Add(new Label { Text = "Yeni şifre (boş bırakılırsa değişmez)", AutoSize = true, Location = new Point(8, y + 4), Font = Theme.UIBold });
            var pw = new TextBox { Location = new Point(400, y), Width = 240, UseSystemPasswordChar = true };
            p.Controls.Add(pw); y += 44;

            // ---- ağda ortak kullanım: paylaşılan veri klasörü (ayarlar, ürün/kur verileri ve kayıtlı teklifler burada tutulur)
            p.Controls.Add(new Label { Text = "Ortak veri klasörü (ağ klasörü, örn. \\\\sunucu\\TeklifVeri)", AutoSize = true, Location = new Point(8, y + 4), Font = Theme.UIBold });
            var txtRoot = new TextBox { Location = new Point(400, y), Width = 390, Text = Paths.Root == Paths.LocalRoot ? "" : Paths.Root };
            var bRoot = Theme.MakeButton("...", (a, e) => { using (var fb = new FolderBrowserDialog()) if (fb.ShowDialog() == DialogResult.OK) txtRoot.Text = fb.SelectedPath; }, true, 40);
            bRoot.Location = new Point(798, y - 2);
            p.Controls.Add(txtRoot); p.Controls.Add(bRoot); y += 38;
            var bApplyRoot = Theme.MakeButton("🌐 Ortak klasörü uygula", (a, e) => ApplyDataFolder(txtRoot.Text), true);
            bApplyRoot.Location = new Point(400, y); p.Controls.Add(bApplyRoot);
            p.Controls.Add(new Label { Text = "Şu an kullanılan veri klasörü: " + Paths.Root, AutoSize = true, Location = new Point(8, y + 8), Tag = "sub" });
            y += 54;

            var save = Theme.MakeButton("💾 Kaydet", (a, e) =>
            {
                s.AppName = fields["AppName"].Text; App.Global.AppName = s.AppName; App.SaveGlobal(); s.AppIcon = Paths.Import(fields["AppIcon"].Text);
                s.LeftLogo = Paths.Import(fields["LeftLogo"].Text); s.RightLogo = Paths.Import(fields["RightLogo"].Text);
                s.Watermark1 = Paths.Import(fields["Watermark1"].Text); s.Watermark2 = Paths.Import(fields["Watermark2"].Text); s.Watermark3 = Paths.Import(fields["Watermark3"].Text);
                int al; s.WatermarkAlpha = int.TryParse(fields["WatermarkAlpha"].Text, out al) ? Math.Max(0, Math.Min(100, al)) : 20;
                s.WideLogo = Paths.Import(fields["WideLogo"].Text);
                int wa; s.WideLogoAlpha = int.TryParse(fields["WideLogoAlpha"].Text, out wa) ? Math.Max(0, Math.Min(100, wa)) : 20;
                int pd; s.PriceDecimals = int.TryParse(fields["PriceDecimals"].Text, out pd) ? Math.Max(0, Math.Min(4, pd)) : 0;
                s.CompanyText = fields["CompanyText"].Text.Replace("\r\n", "\n");
                string newBase = fields["ImageBaseUrl"].Text.Trim(), newSuf = fields["ImageSuffix"].Text.Trim();
                bool imgChanged = newBase != s.ImageBaseUrl || newSuf != s.ImageSuffix;
                s.ImageBaseUrl = newBase; s.ImageSuffix = newSuf;
                s.DocBaseUrl = fields["DocBaseUrl"].Text.Trim(); s.DocSuffix = fields["DocSuffix"].Text.Trim();
                int dk; s.DocKeyLength = int.TryParse(fields["DocKeyLength"].Text, out dk) ? Math.Max(0, Math.Min(30, dk)) : 3;
                if (App.IsSsh) s.FormCode = fields["FormCode"].Text.Trim();
                double kdv; s.Kdv = U.TryNum(fields["Kdv"].Text.Replace("%", ""), out kdv) ? kdv / 100.0 : 0.10;
                s.UpdateManifestUrl = fields["UpdateManifestUrl"].Text.Trim();
                if (pw.Text.Length > 0) { if (pw.Text.Length < 4) { MessageBox.Show("Şifre en az 4 karakter olmalı.", "Uyarı"); return; } s.SetPassword(pw.Text); pw.Clear(); }
                if (imgChanged) ImageService.ClearCache();
                SheetRenderer.ClearImageCache();
                App.SaveSettings(); App.Raise("settings");
                MessageBox.Show("Ayarlar kaydedildi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
            save.Location = new Point(400, y);
            p.Controls.Add(save);
            return p;
        }


        // ---------------------------------------------------------- GÖRÜNÜM (5 tema + özel + koyu mod)
        Control PageAppearance()
        {
            var s = App.Settings;
            var p = new Panel { AutoScroll = true };
            p.Controls.Add(new Label { Text = "Tema seçin (5 hazır tema + 1 özel tema)", Font = Theme.Title, AutoSize = true, Location = new Point(8, 6) });
            int x = 8;
            var swatches = new List<Button>();
            foreach (var name in Theme.Names)
            {
                string nm = name;
                var b = new Button { Text = nm, Width = 128, Height = 64, FlatStyle = FlatStyle.Flat, Location = new Point(x, 52), Font = Theme.UIBold, Tag = "keep", Cursor = Cursors.Hand };
                x += 138;
                swatches.Add(b); p.Controls.Add(b);
                b.Click += (a, e) => { s.Theme = nm; s.DarkMode = false; Save(); Mark(); };
            }
            Action paint = null;
            Mark = () =>
            {
                for (int i = 0; i < swatches.Count; i++)
                {
                    string nm = Theme.Names[i]; var old = s.Theme; var od = s.DarkMode;
                    s.Theme = nm; s.DarkMode = false; var pal = Theme.P; s.Theme = old; s.DarkMode = od;
                    swatches[i].BackColor = pal.Accent; swatches[i].ForeColor = Color.White;
                    swatches[i].FlatAppearance.BorderSize = nm == s.Theme ? 4 : 0;
                    swatches[i].FlatAppearance.BorderColor = Theme.P.Text;
                    swatches[i].Text = (nm == s.Theme ? "✔ " : "") + nm;
                }
            };
            Mark();
            var dark = new CheckBox { Text = "Koyu mod (üstteki 🌙 / ☀ düğmesi seçili tema ile koyu mod arasında geçiş yapar)", AutoSize = true, Location = new Point(8, 132), Checked = s.DarkMode };
            dark.CheckedChanged += (a, e) => { s.DarkMode = dark.Checked; Save(); };
            p.Controls.Add(dark);

            p.Controls.Add(new Label { Text = "Özel tema renkleri (renk kodu, örn. #1F6F8B)", Font = Theme.UIBold, AutoSize = true, Location = new Point(8, 176) });
            var fields = new Dictionary<string, TextBox>();
            string[][] defs = { new[] { "CustomBack", "Arka plan" }, new[] { "CustomCard", "Kart / tablo zemini" }, new[] { "CustomText", "Yazı rengi" }, new[] { "CustomAccent", "Vurgu (buton/sekme)" }, new[] { "CustomHeader", "Tablo başlığı" } };
            string[] vals = { s.CustomBack, s.CustomCard, s.CustomText, s.CustomAccent, s.CustomHeader };
            int y = 206;
            for (int i = 0; i < defs.Length; i++)
            {
                p.Controls.Add(new Label { Text = defs[i][1], AutoSize = true, Location = new Point(8, y + 5) });
                var t = new TextBox { Text = vals[i], Width = 110, Location = new Point(190, y) };
                var sw = new Panel { Size = new Size(28, 24), Location = new Point(310, y), BorderStyle = BorderStyle.FixedSingle, Tag = "keep" };
                Action upd = () => { try { sw.BackColor = ColorTranslator.FromHtml(t.Text); } catch { } };
                t.TextChanged += (a, e) => upd(); upd();
                var pick = Theme.MakeButton("🎨", (a, e) => { using (var cd = new ColorDialog()) if (cd.ShowDialog() == DialogResult.OK) t.Text = ColorTranslator.ToHtml(cd.Color); }, true, 40);
                pick.Location = new Point(346, y - 4);
                p.Controls.Add(t); p.Controls.Add(sw); p.Controls.Add(pick);
                fields[defs[i][0]] = t; y += 36;
            }
            var apply = Theme.MakeButton("✔ Özel temayı uygula", (a, e) =>
            {
                Func<string, string, string> ok = (v, d) => { try { ColorTranslator.FromHtml(v); return v; } catch { return d; } };
                s.CustomBack = ok(fields["CustomBack"].Text, s.CustomBack); s.CustomCard = ok(fields["CustomCard"].Text, s.CustomCard);
                s.CustomText = ok(fields["CustomText"].Text, s.CustomText); s.CustomAccent = ok(fields["CustomAccent"].Text, s.CustomAccent);
                s.CustomHeader = ok(fields["CustomHeader"].Text, s.CustomHeader);
                s.Theme = "Özel"; s.DarkMode = false; dark.Checked = false; Save(); Mark();
            });
            apply.Location = new Point(190, y + 6);
            p.Controls.Add(apply);

            // ---- ekran ölçekleme (farklı çözünürlük / DPI'larda tasarımın bozulmaması)
            int dy = y + 64;
            p.Controls.Add(new Label { Text = "Ekran ölçekleme (uygulamayı yeniden başlatınca geçerli olur)", Font = Theme.UIBold, AutoSize = true, Location = new Point(8, dy) });
            var cmbDpi = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 520, Location = new Point(8, dy + 28) };
            cmbDpi.Items.Add("Sabit — tasarım her bilgisayarda aynı kalır (önerilen)");
            cmbDpi.Items.Add("Net — yüksek çözünürlüklü ekranlarda keskin yazı (deneysel, kayma olabilir)");
            cmbDpi.SelectedIndex = App.Global.DpiMode == "Net" ? 1 : 0;
            cmbDpi.SelectedIndexChanged += (a, e) =>
            {
                App.Global.DpiMode = cmbDpi.SelectedIndex == 1 ? "Net" : "Sabit"; App.SaveGlobal();
                MessageBox.Show("Ekran ölçekleme ayarı kaydedildi. Uygulamayı kapatıp yeniden açın.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            p.Controls.Add(cmbDpi);
            return p;
        }

        Action Mark;
        void Save() { App.SaveSettings(); SheetRenderer.ClearImageCache(); App.Raise("theme"); }

        // ---------------------------------------------------------- VERİ KAYNAKLARI
        Control PageSources()
        {
            var p = new Panel();
            var cmb = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
            string[] keys = App.IsKurumsal ? new[] { "Urunler", "Urunler_USD", "Urunler_EUR", "Calisma", "Maliyetler", "Maliyet", "Kurlar" } : App.IsOnline ? new[] { "Urunler", "Urunler_USD", "Urunler_EUR", "Maliyet", "Kurlar" } : new[] { "Urunler", "Kurlar" };
            foreach (var k in keys) cmb.Items.Add(SyncService.JobTitle(k) + "  (" + k + ")");
            var holder = new Panel { Dock = DockStyle.Fill };
            cmb.SelectedIndexChanged += (s, e) =>
            {
                holder.Controls.Clear();
                holder.Controls.Add(new SourceConfigEditor(keys[cmb.SelectedIndex]));
                Theme.Apply(holder);
            };
            p.Controls.Add(holder); p.Controls.Add(cmb);
            cmb.SelectedIndex = 0;
            return p;
        }

        // ---------------------------------------------------------- FİYAT GRUPLARI
        Control PageGroups()
        {
            var g = NewGrid(false);
            g.Columns.Add("t", "Grup Adı (örn. Suni Deri)");
            g.Columns.Add("v", "Maliyetler 'Varyant Grubu' değeri (örn. A-Suni Deri)");
            g.Columns.Add("k", "Ürünler kaynağındaki fiyat alanı (fiyat0..fiyat3)");
            g.Columns.Add("c", "Renk (#RRGGBB)");
            foreach (var x in App.Settings.Groups) g.Rows.Add(x.Title, x.Variant, x.PriceKey, x.Color);
            Action save = () =>
            {
                var s = App.Settings;
                for (int i = 0; i < s.Groups.Count && i < g.Rows.Count; i++)
                {
                    s.Groups[i].Title = Convert.ToString(g.Rows[i].Cells[0].Value ?? "").Trim();
                    s.Groups[i].Variant = Convert.ToString(g.Rows[i].Cells[1].Value ?? "").Trim();
                    s.Groups[i].PriceKey = Convert.ToString(g.Rows[i].Cells[2].Value ?? "").Trim();
                    s.Groups[i].Color = Convert.ToString(g.Rows[i].Cells[3].Value ?? "#4F81BD").Trim();
                }
                App.SaveSettings();
                Store.RebuildFrom("Calisma"); Store.Save("Calisma");     // sadece değer değişince bir kez hesaplanır
                App.Raise("settings"); App.Raise("data:Calisma"); App.Raise("offer");
                MessageBox.Show("Kaydedildi ve Çalışma Dosyası değerleri yeniden hesaplandı.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            return Wrap(g, save, "Örn. \"C-TİP 4 (SYNERGY)\" gibi değerler değişirse buradan güncelleyin.");
        }

        /// <summary>
        /// Ortak (ağ) veri klasörünü ayarlar. Klasör, uygulamanın yanındaki "veri_klasoru.txt" dosyasına yazılır; uygulama ağda ortak
        /// bir yerden çalıştırılıyorsa tüm bilgisayarlar ayar yapmadan aynı ayarları, verileri ve teklifleri kullanır.
        /// </summary>
        void ApplyDataFolder(string target)
        {
            target = (target ?? "").Trim().Trim('"');
            try
            {
                if (target == "")
                {
                    Paths.SetPointer("");
                    MessageBox.Show("Ortak klasör ayarı kaldırıldı. Uygulama yeniden açılınca bu bilgisayardaki yerel klasör kullanılacak.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Directory.CreateDirectory(target);
                string test = Path.Combine(target, "_yazma_testi.tmp");
                File.WriteAllText(test, "x"); File.Delete(test);
            }
            catch (Exception ex) { MessageBox.Show("Bu klasöre yazılamadı. Ağ yolunu ve izinleri kontrol edin.\n\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }

            bool same = string.Equals(Path.GetFullPath(target).TrimEnd('\\'), Path.GetFullPath(Paths.Root).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            if (!same)
            {
                bool hasData = File.Exists(Path.Combine(target, "settings.json")) || Directory.Exists(Path.Combine(target, "Profiles"));
                if (hasData)
                {
                    if (MessageBox.Show("Seçilen klasörde zaten ayar ve veri bulundu. Bu klasör olduğu gibi kullanılacak; bu bilgisayardaki mevcut veriler kopyalanmayacak. Devam edilsin mi?",
                        "Ortak klasör", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                }
                else if (MessageBox.Show("Mevcut ayarlar, ürün/kur verileri ve kayıtlı teklifler yeni klasöre kopyalansın mı?\n\n(Evet önerilir; diğer bilgisayarlar da bu verileri görür.)",
                    "Ortak klasör", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    try { App.SaveSettings(); Paths.CopyDataTo(target); }
                    catch (Exception ex) { MessageBox.Show("Kopyalama sırasında hata: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
                }
            }
            string where = Paths.SetPointer(target);
            MessageBox.Show("Ortak veri klasörü kaydedildi.\n\nKaydedilen yer: " + (where == "" ? "(yazılamadı)" : where) +
                "\n\nUygulamayı kapatıp yeniden açın." +
                (where.StartsWith("uygulama klasörü") ? "\nUygulama ağda ortak bir yerden çalıştırıldığı için diğer bilgisayarlar da otomatik olarak bu klasörü kullanacak." : "\nBu ayar yalnızca bu bilgisayar için geçerli; diğer bilgisayarlarda da aynı işlemi yapın."),
                "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ---------------------------------------------------------- GÖRSELLER (görünürlük, yeni görsel ekleme)
        Control PageImages()
        {
            var s = App.Settings;
            var g = NewGrid(false);
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Görsel", ReadOnly = true, FillWeight = 24 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dosya", ReadOnly = true, FillWeight = 32 });
            g.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Göster", FillWeight = 8 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Opaklık % (boş = varsayılan)", FillWeight = 14 });
            var anc = new DataGridViewComboBoxColumn { HeaderText = "Konum referansı (ek görsel)", FlatStyle = FlatStyle.Flat, FillWeight = 22 };
            anc.Items.Add("Sayfa üstü"); anc.Items.Add("Alt şerit");
            g.Columns.Add(anc);
            var ids = new List<string>();

            Action apply = () => { App.SaveSettings(); SheetRenderer.ClearImageCache(); App.Raise("settings"); };
            Action fill = () =>
            {
                g.Rows.Clear(); ids.Clear();
                Action<string, string, string, bool> add = (id, name, file, hasAlpha) =>
                {
                    var a = s.Adj(id);
                    int ri = g.Rows.Add(name, file, a.Visible, hasAlpha && a.Alpha >= 0 ? a.Alpha.ToString() : "", null);
                    g.Rows[ri].Cells[4].ReadOnly = true;
                    if (!hasAlpha) g.Rows[ri].Cells[3].ReadOnly = true;
                    ids.Add(id);
                };
                add("logoL", "Sol logo", s.LeftLogo, false); add("logoR", "Sağ logo", s.RightLogo, false);
                add("wm1", "Silik ikon 1", s.Watermark1, true); add("wm2", "Silik ikon 2", s.Watermark2, true); add("wm3", "Silik ikon 3", s.Watermark3, true);
                add("wide", "Not üstü silik logo", s.WideLogo, true);
                foreach (var p in s.FooterImages) add("foot:" + p, "Alt şerit görseli", p, false);
                foreach (var e in s.ExtraImages)
                {
                    int ri = g.Rows.Add("Ek: " + e.Name, e.Path, e.Visible, e.Alpha.ToString(), e.Anchor == "footer" ? "Alt şerit" : "Sayfa üstü");
                    ids.Add("x:" + e.Id);
                }
            };
            fill();

            Action save = () =>
            {
                for (int i = 0; i < ids.Count && i < g.Rows.Count; i++)
                {
                    var row = g.Rows[i]; string id = ids[i];
                    bool vis = row.Cells[2].Value is bool && (bool)row.Cells[2].Value;
                    int alpha; bool has = int.TryParse(Convert.ToString(row.Cells[3].Value ?? "").Replace("%", "").Trim(), out alpha);
                    if (has) alpha = Math.Max(0, Math.Min(100, alpha));
                    if (id.StartsWith("x:"))
                    {
                        var ex = s.ExtraImages.FirstOrDefault(x => "x:" + x.Id == id);
                        if (ex != null) { ex.Visible = vis; ex.Alpha = has ? alpha : 100; ex.Anchor = Convert.ToString(row.Cells[4].Value) == "Alt şerit" ? "footer" : "top"; }
                    }
                    else { var a = s.Adj(id); a.Visible = vis; a.Alpha = has && !row.Cells[3].ReadOnly ? alpha : -1; }
                }
                apply();
                MessageBox.Show("Kaydedildi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            var bAdd = Theme.MakeButton("➕ Yeni görsel ekle", (a, e) =>
            {
                using (var d = new OpenFileDialog { Filter = "Görseller (PNG, JPG)|*.png;*.jpg;*.jpeg" })
                    if (d.ShowDialog() == DialogResult.OK)
                    {
                        s.ExtraImages.Add(new ExtraImage { Name = Path.GetFileNameWithoutExtension(d.FileName), Path = Paths.Import(d.FileName) });
                        apply(); fill();
                        MessageBox.Show("Görsel eklendi. Teklif sekmesinde \"Logo/Görsel Düzenle\" ile istediğiniz yere sürükleyip boyutlandırın.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
            }, true);
            var bDel = Theme.MakeButton("🗑 Seçili ek görseli sil", (a, e) =>
            {
                if (g.CurrentRow == null || g.CurrentRow.Index >= ids.Count || !ids[g.CurrentRow.Index].StartsWith("x:")) { MessageBox.Show("Sadece sonradan eklenen (Ek:) görseller silinir. Diğerlerini 'Göster' kutusundan gizleyebilirsiniz.", "Bilgi"); return; }
                string id = ids[g.CurrentRow.Index];
                s.ExtraImages.RemoveAll(x => "x:" + x.Id == id); apply(); fill();
            }, true);
            var bReset = Theme.MakeButton("↺ Seçili görselin konumunu sıfırla", (a, e) =>
            {
                if (g.CurrentRow == null || g.CurrentRow.Index >= ids.Count) return;
                string id = ids[g.CurrentRow.Index];
                if (id.StartsWith("x:")) { var ex = s.ExtraImages.FirstOrDefault(x => "x:" + x.Id == id); if (ex != null) { ex.X = 40; ex.Y = 40; ex.W = 120; ex.H = 120; } }
                else { var ad = s.Adj(id); ad.Dx = ad.Dy = ad.Dw = ad.Dh = 0; }
                apply();
            }, true);
            var bFoot = Theme.MakeButton("🎞 Alt şerit görsellerini düzenle...", (a, e) => { using (var d = new FooterDialog()) d.ShowDialog(this); fill(); apply(); }, true);
            return Wrap(g, save, "Konum ve boyut, Teklif sekmesindeki \"Logo/Görsel Düzenle\" ile sürükleyerek ayarlanır. Burada görünürlük, opaklık ve yeni görsel eklenir.", bAdd, bDel, bReset, bFoot);
        }

        // ---------------------------------------------------------- E-POSTA (SMTP)
        Control PageMail()
        {
            var s = App.Settings;
            var p = new Panel { AutoScroll = true };
            int y = 10;
            Func<string, Control, int, Control> row = (label, ctl, h) =>
            {
                p.Controls.Add(new Label { Text = label, AutoSize = true, Location = new Point(8, y + 4), Font = Theme.UIBold });
                ctl.Location = new Point(260, y); ctl.Width = 480; if (h > 0) ctl.Height = h;
                p.Controls.Add(ctl); y += (h > 0 ? h : 26) + 10; return ctl;
            };
            var host = (TextBox)row("SMTP sunucusu (örn. smtp.firma.com)", new TextBox { Text = s.MailHost }, 0);
            var port = (TextBox)row("Port (genelde 587 veya 465)", new TextBox { Text = s.MailPort.ToString() }, 0);
            var ssl = new CheckBox { Text = "SSL/TLS kullan", AutoSize = true, Checked = s.MailSsl }; row("Güvenli bağlantı", ssl, 0);
            var user = (TextBox)row("Kullanıcı adı (genelde e-posta adresi)", new TextBox { Text = s.MailUser }, 0);
            var pass = (TextBox)row("Şifre (boş bırakılırsa değişmez)", new TextBox { UseSystemPasswordChar = true }, 0);
            var from = (TextBox)row("Gönderen e-posta adresi", new TextBox { Text = s.MailFrom }, 0);
            var fromName = (TextBox)row("Gönderen adı", new TextBox { Text = s.MailFromName }, 0);
            var subject = (TextBox)row("Konu şablonu", new TextBox { Text = s.MailSubject }, 0);
            var body = (TextBox)row("Mesaj şablonu", new TextBox { Text = s.MailBody, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true }, 120);
            p.Controls.Add(new Label { Text = "Şablonda kullanılabilir: {ad} (proje/firma adı), {tarih}, {tutar}, {no}. Şifre ayar dosyasında gizlenmiş olarak saklanır; Office 365/Gmail için uygulama şifresi gerekebilir.", AutoSize = false, Size = new Size(740, 40), Location = new Point(8, y), Tag = "sub" });
            y += 48;

            Action saveIt = () =>
            {
                int pt; s.MailHost = host.Text.Trim(); s.MailPort = int.TryParse(port.Text, out pt) ? pt : 587; s.MailSsl = ssl.Checked;
                s.MailUser = user.Text.Trim(); if (pass.Text.Length > 0) { s.MailPassEnc = Secret.Protect(pass.Text); pass.Clear(); }
                s.MailFrom = from.Text.Trim(); s.MailFromName = fromName.Text.Trim(); s.MailSubject = subject.Text; s.MailBody = body.Text;
                App.SaveSettings();
            };
            var bSave = Theme.MakeButton("💾 Kaydet", (a, e) => { saveIt(); MessageBox.Show("Kaydedildi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information); });
            bSave.Location = new Point(260, y); p.Controls.Add(bSave);
            var bTest = Theme.MakeButton("📨 Test e-postası gönder", async (a, e) =>
            {
                saveIt();
                string to = string.IsNullOrWhiteSpace(s.MailFrom) ? s.MailUser : s.MailFrom;
                try { await MailService.SendAsync(to, "", "Teklif uygulaması test e-postası", "Bu bir test e-postasıdır. E-posta ayarlarınız çalışıyor.", null); MessageBox.Show("Test e-postası gönderildi: " + to, "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information); }
                catch (Exception ex) { MessageBox.Show("Gönderilemedi:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }, true);
            bTest.Location = new Point(380, y); p.Controls.Add(bTest);
            return p;
        }

        // ---------------------------------------------------------- TEKLİF DURUMLARI (tüm formlar)
        Control PageStatuses()
        {
            var g = NewGrid(true);
            g.Columns.Add("n", "Durum adı (örn. Onaylandı)");
            g.Columns.Add("c", "Renk kodu (#RRGGBB)");
            foreach (var x in App.Settings.Statuses) g.Rows.Add(x.Name, x.Color);
            g.CellFormatting += (a, e) =>
            {
                if (e.ColumnIndex == 1 && e.RowIndex >= 0 && e.RowIndex < g.Rows.Count && !g.Rows[e.RowIndex].IsNewRow)
                    try { e.CellStyle.BackColor = ColorTranslator.FromHtml(Convert.ToString(g.Rows[e.RowIndex].Cells[1].Value ?? "")); e.CellStyle.ForeColor = Color.White; } catch { }
            };
            Action save = () =>
            {
                var list = new List<StatusItem>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DataGridViewRow r in g.Rows)
                {
                    if (r.IsNewRow) continue;
                    string n = Convert.ToString(r.Cells[0].Value ?? "").Trim(); if (n == "" || !seen.Add(n)) continue;
                    string c = Convert.ToString(r.Cells[1].Value ?? "").Trim();
                    try { ColorTranslator.FromHtml(c); } catch { c = "#9E9E9E"; }
                    list.Add(new StatusItem { Name = n, Color = c });
                }
                App.Settings.Statuses = list; App.SaveSettings(); App.Raise("archive");
                MessageBox.Show("Kaydedildi. Tekliflerim sekmesinde durumlar ve filtre güncellendi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            var pick = Theme.MakeButton("🎨 Seçili satırın rengini seç", (a, e) =>
            {
                if (g.CurrentRow == null || g.CurrentRow.IsNewRow) return;
                using (var cd = new ColorDialog()) if (cd.ShowDialog() == DialogResult.OK) g.CurrentRow.Cells[1].Value = ColorTranslator.ToHtml(cd.Color);
            }, true);
            return Wrap(g, save, "Durum ekleyip silebilir, adını ve rengini değiştirebilirsiniz. Tekliflerim sekmesinde teklife durum atanır ve duruma göre filtrelenir.", pick);
        }

        // ---------------------------------------------------------- KABULLER (SSH): ham maliyete göre kar oranı
        Control PageRanges()
        {
            var g = NewGrid(true);
            g.Columns.Add("lo", "Ham maliyet — alt sınır (TL, dahil)");
            g.Columns.Add("hi", "Üst sınır (TL, hariç) — boş/0 = sınırsız");
            g.Columns.Add("rate", "Kar oranı (%)");
            foreach (var r in App.Settings.Ranges) g.Rows.Add(r.Lo.ToString(U.TR), r.Hi.ToString(U.TR), (r.Rate * 100).ToString("0.##", U.TR));
            Action save = () =>
            {
                var list = new List<KarRange>(); double d;
                foreach (DataGridViewRow r in g.Rows)
                {
                    if (r.IsNewRow) continue;
                    string a = Convert.ToString(r.Cells[0].Value ?? ""), b = Convert.ToString(r.Cells[1].Value ?? ""), c = Convert.ToString(r.Cells[2].Value ?? "");
                    if (a.Trim() == "" && b.Trim() == "" && c.Trim() == "") continue;
                    list.Add(new KarRange { Lo = U.TryNum(a, out d) ? d : 0, Hi = U.TryNum(b, out d) ? d : 0, Rate = U.TryNum(c.Replace("%", ""), out d) ? d / 100.0 : 0 });
                }
                App.Settings.Ranges = list.OrderBy(x => x.Lo).ToList();
                App.SaveSettings(); App.Raise("offer");
                MessageBox.Show("Kaydedildi. Teklifteki Kar % ve birim fiyatlar yeni aralıklara göre güncellendi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            return Wrap(g, save, "Satır ekleyip silebilirsiniz. Ham maliyet (Malzeme + İşçilik) hangi aralığa düşerse o satırdaki kar oranı uygulanır.");
        }

        // ---------------------------------------------------------- KATEGORİLER
        Control PageCategories()
        {
            var g = NewGrid(true);
            g.Columns.Add("k", "Kategori Kodu (Maliyetler MK1, örn. 01-Koltuk)");
            g.Columns.Add("n", "Gösterilen Ad (örn. Koltuk)");
            foreach (var c in App.Settings.Categories) g.Rows.Add(c.Key, c.Name);
            Action save = () =>
            {
                var old = App.Settings.Categories;
                var list = new List<CategoryRate>();
                foreach (DataGridViewRow r in g.Rows)
                {
                    if (r.IsNewRow) continue;
                    string k = Convert.ToString(r.Cells[0].Value ?? "").Trim(); if (k == "") continue;
                    var ex = old.FirstOrDefault(x => x.Key == k);
                    list.Add(new CategoryRate { Key = k, Name = Convert.ToString(r.Cells[1].Value ?? "").Trim(), Faaliyet = ex?.Faaliyet ?? 0.14, Nakliye = ex?.Nakliye ?? 0.05, Montaj = ex?.Montaj ?? 0 });
                }
                App.Settings.Categories = list; App.SaveSettings(); App.Raise("rates");
                MessageBox.Show("Kaydedildi. Oranlar Teklif 2 sekmesinden düzenlenir.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            return Wrap(g, save, "Oranlar (faaliyet/nakliye/montaj) Teklif 2 sekmesinde ayarlanır.");
        }

        // ---------------------------------------------------------- TEKLİF METİNLERİ
        Control PageLabels()
        {
            var g = NewGrid(true);
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Alan (yeni eklerken benzersiz ad yazın)", FillWeight = 16 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "₺ - TL", FillWeight = 28, DefaultCellStyle = { WrapMode = DataGridViewTriState.True } });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "$ - Dolar", FillWeight = 28, DefaultCellStyle = { WrapMode = DataGridViewTriState.True } });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "€ - Euro", FillWeight = 28, DefaultCellStyle = { WrapMode = DataGridViewTriState.True } });
            g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            foreach (var l in App.Settings.Labels)
            {
                int ri = g.Rows.Add(l.Key, l.TL, l.USD, l.EUR);
                g.Rows[ri].Cells[0].ReadOnly = AppSettings.BuiltinLabels.Contains(l.Key);   // hazır alanların adı değişmez
            }
            Action save = () =>
            {
                var list = new List<LabelRow>(); var seen = new HashSet<string>();
                foreach (DataGridViewRow r in g.Rows)
                {
                    if (r.IsNewRow) continue;
                    string k = Convert.ToString(r.Cells[0].Value ?? "").Trim(); if (k == "" || !seen.Add(k)) continue;
                    list.Add(new LabelRow { Key = k, TL = Convert.ToString(r.Cells[1].Value ?? ""), USD = Convert.ToString(r.Cells[2].Value ?? ""), EUR = Convert.ToString(r.Cells[3].Value ?? "") });
                }
                // hazır alanlar silinmiş olsa bile geri eklenir
                foreach (var old in App.Settings.Labels) if (AppSettings.BuiltinLabels.Contains(old.Key) && !seen.Contains(old.Key)) list.Add(old);
                App.Settings.Labels = list; App.SaveSettings(); App.Raise("settings");
                MessageBox.Show("Kaydedildi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            return Wrap(g, save, "Hazır alanlar dışında YENİ satır ekleyebilirsiniz: eklenen metinler Teklif'te Not alanının altına ek metin olarak yazılır (seçili kura göre ₺/$/€ metni).");
        }

        // ---------------------------------------------------------- KİŞİLER
        Control PagePeople()
        {
            var g = NewGrid(true);
            g.Columns.Add("n", "Ad Soyad (Satış Yöneticisi listesi)");
            g.Columns.Add("e", "E-posta");
            g.Columns.Add("t", "Telefon");
            foreach (var x in App.Settings.People) g.Rows.Add(x.Name, x.Email, x.Phone);
            Action save = () =>
            {
                var list = new List<Person>();
                foreach (DataGridViewRow r in g.Rows)
                {
                    if (r.IsNewRow) continue;
                    string n = Convert.ToString(r.Cells[0].Value ?? "").Trim(); if (n == "") continue;
                    list.Add(new Person { Name = n, Email = Convert.ToString(r.Cells[1].Value ?? "").Trim(), Phone = Convert.ToString(r.Cells[2].Value ?? "").Trim() });
                }
                App.Settings.People = list; App.SaveSettings(); App.Raise("settings");
                MessageBox.Show("Kaydedildi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            return Wrap(g, save, "Teklif sekmesindeki Satış Yöneticisi listesi ve telefon/e-posta bilgisi buradan gelir.");
        }

        // ---------------------------------------------------------- GÖREVLER
        Control PageTasks()
        {
            var g = NewGrid(true);
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Görev Adı", FillWeight = 30 });
            var jobCol = new DataGridViewComboBoxColumn { HeaderText = "Güncellenecek Veri", FillWeight = 20, FlatStyle = FlatStyle.Flat };
            jobCol.Items.AddRange(SchedulerService.Jobs);
            g.Columns.Add(jobCol);
            g.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Etkin", FillWeight = 8 });
            var unitCol = new DataGridViewComboBoxColumn { HeaderText = "Aralık Birimi", FillWeight = 14, FlatStyle = FlatStyle.Flat };
            unitCol.Items.AddRange(SchedulerService.Units);
            g.Columns.Add(unitCol);
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Her (sayı)", FillWeight = 10 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Başlangıç (SS:dd)", FillWeight = 14 });
            foreach (var t in App.Settings.Tasks) g.Rows.Add(t.Name, t.Job, t.Enabled, t.Unit, t.Every.ToString(), t.StartTime);
            g.DataError += (s, e) => { e.ThrowException = false; };

            Func<List<TaskItem>> read = () =>
            {
                var list = new List<TaskItem>();
                int idx = 0;
                foreach (DataGridViewRow r in g.Rows)
                {
                    if (r.IsNewRow) continue;
                    var old = idx < App.Settings.Tasks.Count ? App.Settings.Tasks[idx] : null; idx++;
                    int n; if (!int.TryParse(Convert.ToString(r.Cells[4].Value ?? "1"), out n) || n < 1) n = 1;
                    list.Add(new TaskItem
                    {
                        Id = old?.Id ?? Guid.NewGuid().ToString("N").Substring(0, 8),
                        Name = Convert.ToString(r.Cells[0].Value ?? "Görev"),
                        Job = Convert.ToString(r.Cells[1].Value ?? "Tumu"),
                        Enabled = r.Cells[2].Value is bool && (bool)r.Cells[2].Value,
                        Unit = Convert.ToString(r.Cells[3].Value ?? "Gün"),
                        Every = n,
                        StartTime = Convert.ToString(r.Cells[5].Value ?? "08:00")
                    });
                }
                return list;
            };

            Action apply = () =>
            {
                App.Settings.Tasks = read();
                App.SaveSettings();
                string res = SchedulerService.Apply(App.Settings.Tasks);
                MessageBox.Show(res + "\n\nGörevler uygulama kapalıyken de (oturum açıkken) arka planda çalışır.", "Görevler", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            var bApply = Theme.MakeButton("⏱ Uygula (Zamanlayıcıya kaydet)", (s, e) => apply());
            var bRun = Theme.MakeButton("▶ Seçili görevi şimdi çalıştır", async (s, e) =>
            {
                if (g.CurrentRow == null || g.CurrentRow.IsNewRow) return;
                string job = Convert.ToString(g.CurrentRow.Cells[1].Value ?? "Tumu");
                int rix = g.CurrentRow.Index; string tid = rix < App.Settings.Tasks.Count ? App.Settings.Tasks[rix].Id : null;
                string res = await System.Threading.Tasks.Task.Run(() => SyncService.RunAsync(job, null, default, tid));
                MessageBox.Show(res, "Sonuç", MessageBoxButtons.OK, MessageBoxIcon.Information);
                ReadLog();
            }, true);
            var bLog = Theme.MakeButton("📜 Günlüğü yenile", (s, e) => ReadLog(), true);

            var p = new Panel();
            txtLog = new TextBox { Dock = DockStyle.Bottom, Height = 150, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 9f) };
            var wrap = Wrap(g, () => { App.Settings.Tasks = read(); App.SaveSettings(); MessageBox.Show("Kaydedildi (zamanlayıcıya kaydetmek için Uygula'ya basın).", "Bilgi"); },
                "Aralık: Dakika / Saat / Gün / Hafta / Ay.  Örn. Gün + 1 + 08:00 = her gün 08:00.", bApply, bRun, bLog);
            wrap.Dock = DockStyle.Fill;
            p.Controls.Add(wrap); p.Controls.Add(txtLog);
            ReadLog();
            return p;
        }

        void ReadLog()
        {
            try
            {
                if (txtLog == null) return;
                if (!File.Exists(Paths.LogFile)) { txtLog.Text = "Henüz görev günlüğü yok."; return; }
                var lines = File.ReadAllLines(Paths.LogFile);
                txtLog.Text = string.Join(Environment.NewLine, lines.Skip(Math.Max(0, lines.Length - 60)));
                txtLog.SelectionStart = txtLog.TextLength; txtLog.ScrollToCaret();
            }
            catch { }
        }
    }
}
