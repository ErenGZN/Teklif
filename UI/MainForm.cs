using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    public class MainForm : Form
    {
        class Tab
        {
            public string Key, Title; public Func<Control> Make; public bool Hidden; public TabButton Btn; public Control View;
        }

        FlowLayoutPanel menu;
        Panel brandPanel;
        FlowLayoutPanel rightPanel;
        readonly ToolTip tip = new ToolTip();
        Panel content, top;
        Label lblStatus, lblBrand;
        PictureBox picLogo;
        RoundButton btnTheme, btnUpdate, btnAll, btnLock;
        readonly List<Tab> tabs = new List<Tab>();
        Tab current;
        System.Windows.Forms.Timer stampTimer;
        string lastStamp = "";

        public MainForm()
        {
            App.CaptureUi();
            Text = App.FormTitle(App.Form);
            // Farklı çözünürlükler: pencere ekrana sığacak şekilde küçültülür; ilk açılış tam ekrandır
            var wa = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(1440, wa.Width - 40), Math.Min(880, wa.Height - 40));
            MinimumSize = new Size(Math.Min(900, wa.Width - 40), Math.Min(560, wa.Height - 40));
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            Font = Theme.UI;
            LoadIcon();

            // ------- üst bar: marka + hap sekmeler + sağ düğmeler -------
            top = new Panel { Dock = DockStyle.Top, Height = 60, Tag = "panel" };
            brandPanel = new Panel { Dock = DockStyle.Left, Width = 290, Tag = "panel", Cursor = Cursors.Hand };
            picLogo = new PictureBox { Size = new Size(34, 34), Location = new Point(14, 13), SizeMode = PictureBoxSizeMode.Zoom, Tag = "keep" };
            lblBrand = new Label { AutoSize = false, Location = new Point(54, 8), Size = new Size(232, 44), TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI Semibold", 10f), Tag = "keep" };
            brandPanel.Controls.Add(picLogo); brandPanel.Controls.Add(lblBrand);
            EventHandler openMenu = (s0, e0) => ShowFormMenu(brandPanel);
            brandPanel.Click += openMenu; lblBrand.Click += openMenu; picLogo.Click += openMenu;
            menu = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, Padding = new Padding(4, 11, 0, 0), Tag = "panel" };
            rightPanel = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, Padding = new Padding(0, 12, 12, 0), Tag = "panel" };
            btnAll = Theme.MakeButton("⟳  Tümünü Güncelle", async (s, e) => await UpdateAll());
            btnUpdate = Theme.MakeButton("⬆  Sürüm", async (s, e) => await CheckUpdate(), true);
            btnTheme = Theme.MakeButton("🌙", (s, e) => ToggleDark(), true, 44);
            btnLock = Theme.MakeButton("🔒 Kilitle", (s, e) => Lock(), true);
            btnLock.Visible = false;
            foreach (var b in new Control[] { btnLock, btnAll, btnUpdate, btnTheme }) rightPanel.Controls.Add(b);
            var line = new Panel { Dock = DockStyle.Bottom, Height = 1, Tag = "keep" };
            line.Paint += (s, e) => e.Graphics.Clear(Theme.P.Border);
            top.Controls.Add(menu); top.Controls.Add(rightPanel); top.Controls.Add(brandPanel); top.Controls.Add(line);

            Resize += (s0, e0) => AdjustTopBar();
            lblStatus = new Label { Dock = DockStyle.Bottom, Height = 24, Padding = new Padding(8, 4, 0, 0), Tag = "sub" };
            content = new Panel { Dock = DockStyle.Fill };
            Controls.Add(content); Controls.Add(lblStatus); Controls.Add(top);

            BuildTabs();

            App.Changed += why => { if (why == "settings") { Text = App.FormTitle(App.Form); ApplyBrand(); ApplyTheme(); } else if (why == "theme") ApplyTheme(); else if (why == "form") OnFormChanged(); };
            ApplyBrand();
            ApplyTheme();
            Open(tabs[0]);
            AdjustTopBar();

            stampTimer = new System.Windows.Forms.Timer { Interval = 10000 };
            stampTimer.Tick += (s, e) => { CheckStamp(); App.CheckExternal(); };       // ağdaki diğer bilgisayarların değişikliklerini al
            lastStamp = ReadStamp();
            stampTimer.Start();

            Shown += (s, e) =>
            {
                if (!string.IsNullOrEmpty(Paths.RootNote)) MessageBox.Show(Paths.RootNote, "Ortak veri klasörü", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                if (App.Settings.TasksDirty)
                {
                    App.Settings.TasksDirty = false; App.SaveSettings();
                    try { SchedulerService.Apply(App.Settings.Tasks); } catch { }
                }
                if (Store.Urunler.Count == 0)
                    lblStatus.Text = "  Henüz veri yok: Ayarlar'dan bağlantıları girip \"Tümünü Güncelle\" butonuna basın.";
            };
        }

        // ------------------------------------------------------------ form (Kurumsal / Online / SSH)
        void BuildTabs()
        {
            foreach (var t in tabs) { t.View?.Dispose(); t.View = null; }
            tabs.Clear(); menu.Controls.Clear(); current = null;
            tabs.Add(new Tab { Key = "Teklif", Title = "📄 Teklif", Make = () => new OfferView() });
            if (App.IsKurumsal) tabs.Add(new Tab { Key = "Teklif2", Title = "📊 Teklif 2", Make = () => new Offer2View() });
            tabs.Add(new Tab { Key = "Tekliflerim", Title = "🗂 Tekliflerim", Make = () => new SavedOffersView() });
            tabs.Add(new Tab { Key = "Urunler", Title = "🛒 Ürünler", Make = () => App.IsKurumsal ? (Control)new ProductsView() : new ProductsView2() });
            tabs.Add(new Tab { Key = "Kurlar", Title = "💱 Kurlar", Make = () => new KurlarView() });
            tabs.Add(new Tab { Key = "Bilgi", Title = "📘 Bilgi", Make = () => new InfoView() });
            if (App.IsKurumsal)
            {
                tabs.Add(new Tab { Key = "Calisma", Title = "Çalışma Dosyası", Make = () => new DataTableView("Calisma"), Hidden = true });
                tabs.Add(new Tab { Key = "Maliyetler", Title = "Maliyetler", Make = () => new DataTableView("Maliyetler"), Hidden = true });
            }
            if (!App.IsSsh) tabs.Add(new Tab { Key = "Maliyet", Title = "Maliyet", Make = () => new DataTableView("Maliyet"), Hidden = true });
            tabs.Add(new Tab { Key = "Ayarlar", Title = "⚙ Ayarlar", Make = () => new SettingsView() });
            foreach (var t in tabs)
            {
                var tt = t;
                t.Btn = new TabButton { Text = t.Title, Margin = new Padding(0, 0, 4, 0), Visible = !t.Hidden || App.Unlocked };
                t.Btn.FitWidth();
                t.Btn.Click += (s, e) => Open(tt);
                menu.Controls.Add(t.Btn);
            }
        }

        /// <summary>
        /// Üst çubuk dar ekranda sığmazsa kademeli olarak küçülür: (1) sağ düğmeler sadece ikon, (2) sekmeler kompakt, (3) marka alanı dar.
        /// Yine sığmazsa menü yatay kaydırılabilir.
        /// </summary>
        void AdjustTopBar()
        {
            if (menu == null || tabs.Count == 0) return;
            int avail = top.ClientSize.Width;
            for (int level = 0; level <= 3; level++)
            {
                bool icon = level >= 1, compact = level >= 2, narrow = level >= 3;
                btnAll.Text = icon ? "⟳" : "⟳  Tümünü Güncelle"; btnUpdate.Text = icon ? "⬆" : "⬆  Sürüm"; btnLock.Text = icon ? "🔒" : "🔒 Kilitle";
                if (icon) { tip.SetToolTip(btnAll, "Tümünü Güncelle"); tip.SetToolTip(btnUpdate, "Sürüm Güncelle"); tip.SetToolTip(btnLock, "Kilitle"); }
                foreach (var t in tabs) if (t.Btn.Compact != compact) t.Btn.SetCompact(compact);
                brandPanel.Width = narrow ? 200 : 290;
                lblBrand.Font = new Font("Segoe UI Semibold", narrow ? 9f : 10f); lblBrand.Size = new Size(brandPanel.Width - 58, 44);
                rightPanel.PerformLayout();
                int tabsW = tabs.Where(t => t.Btn.Visible).Sum(t => t.Btn.Width + t.Btn.Margin.Horizontal) + 8;
                if (brandPanel.Width + rightPanel.PreferredSize.Width + tabsW <= avail) break;
            }
        }

        void ShowFormMenu(Control anchor)
        {
            var cm = new ContextMenuStrip { Font = new Font("Segoe UI", 10f) };
            foreach (var f in App.Forms)
            {
                string form = f;
                var it = new ToolStripMenuItem(App.FormTitle(form)) { Checked = form == App.Form };
                it.Click += (s, e) => { if (form != App.Form) App.SwitchForm(form); };
                cm.Items.Add(it);
            }
            cm.Show(anchor, new Point(0, anchor.Height));
        }

        /// <summary>Form değişti: sekmeler, başlık ve tema yeniden kurulur; son seçilen form bir sonraki açılışta hatırlanır.</summary>
        void OnFormChanged()
        {
            Text = App.FormTitle(App.Form);
            BuildTabs();
            lastStamp = ReadStamp();
            ApplyBrand(); ApplyTheme();
            btnLock.Visible = App.Unlocked;
            Open(tabs[0]);
            AdjustTopBar();
            if (App.Settings.TasksDirty)
            {
                App.Settings.TasksDirty = false; App.SaveSettings();
                try { SchedulerService.Apply(App.Settings.Tasks); } catch { }
            }
            lblStatus.Text = Store.Urunler.Count == 0 ? "  Bu form için henüz veri yok: Ayarlar'dan bağlantıları girip \"Tümünü Güncelle\" butonuna basın." : "";
        }

        void LoadIcon()
        {
            try
            {
                string p = Paths.Res(App.Settings.AppIcon);
                if (File.Exists(p))
                {
                    if (p.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)) Icon = new Icon(p);
                    else using (var bmp = new Bitmap(p)) Icon = Icon.FromHandle(bmp.GetHicon());
                }
            }
            catch { }
        }

        void ApplyBrand()
        {
            lblBrand.Text = App.FormTitle(App.Form) + "  ▾";
            try
            {
                string p = Paths.Res(App.Settings.AppIcon);
                picLogo.Image = File.Exists(p) && !p.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ? new Bitmap(p) : null;
            }
            catch { picLogo.Image = null; }
            picLogo.Visible = picLogo.Image != null;
            lblBrand.Left = picLogo.Visible ? 54 : 16;
        }

        // ------------------------------------------------------------ sekme yönetimi
        void Open(Tab t)
        {
            if (t.Key == "Ayarlar" && !App.Unlocked)
            {
                using (var dlg = new PasswordDialog())
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                App.Unlocked = true;
                foreach (var x in tabs.Where(x => x.Hidden)) x.Btn.Visible = true;   // gizli sekmeler aktif olur
                btnLock.Visible = true;
                App.Raise("lock");
            }
            if (t.View == null) { t.View = t.Make(); t.View.Dock = DockStyle.Fill; }
            content.Controls.Clear();
            content.Controls.Add(t.View);
            current = t;
            Highlight();
        }

        void Highlight()
        {
            foreach (var t in tabs) { t.Btn.Selected = t == current; t.Btn.Invalidate(); }
        }

        void Lock()
        {
            App.Unlocked = false;
            foreach (var x in tabs.Where(x => x.Hidden)) { x.Btn.Visible = false; x.View?.Dispose(); x.View = null; }
            var set = tabs.First(x => x.Key == "Ayarlar"); set.View?.Dispose(); set.View = null;
            btnLock.Visible = false;
            App.Raise("lock");
            Open(tabs[0]);
        }

        // ------------------------------------------------------------ tema
        void ApplyTheme()
        {
            BackColor = Theme.P.Back;
            Theme.Apply(this);
            lblBrand.ForeColor = Theme.P.Text;
            btnTheme.Text = Theme.Dark ? "☀" : "🌙";     // ikon: karanlıkta ☀ (seçili temaya dön), aydınlıkta 🌙
            foreach (var t in tabs.Where(x => x.View != null)) Theme.Apply(t.View);
            Highlight();
            top.Invalidate(true);
        }

        /// <summary>Koyu mod ile en son seçili tema arasında geçiş yapar.</summary>
        void ToggleDark()
        {
            App.Settings.DarkMode = !App.Settings.DarkMode;
            App.SaveSettings();
            ApplyTheme();
            App.Raise("theme");
        }

        // ------------------------------------------------------------ güncellemeler
        async System.Threading.Tasks.Task UpdateAll()
        {
            btnAll.Enabled = false;
            try
            {
                string res = await System.Threading.Tasks.Task.Run(() => SyncService.RunAsync("Tumu", s => BeginInvoke(new Action(() => lblStatus.Text = "  " + s))));
                lblStatus.Text = "  " + res.Replace("\n", "   |   ");
                MessageBox.Show(res, "Güncelleme sonucu", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { btnAll.Enabled = true; }
        }

        async System.Threading.Tasks.Task CheckUpdate()
        {
            btnUpdate.Enabled = false;
            try
            {
                var info = await UpdateService.CheckAsync();
                if (!UpdateService.IsNewer(info.Version))
                { MessageBox.Show("Uygulama güncel. Sürüm: " + AppInfo.Version, "Sürüm", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                if (MessageBox.Show("Yeni sürüm bulundu: " + info.Version + "  (mevcut " + AppInfo.Version + ")\n\n" + info.Notes +
                    "\n\nEski sürüm bilgisayardan silinip yenisi kurulacak ve uygulama yeniden başlayacak. Devam edilsin mi?",
                    "Sürüm Güncelle", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                await UpdateService.InstallAsync(info, s => BeginInvoke(new Action(() => lblStatus.Text = "  " + s)));
                Application.Exit();
            }
            catch (Exception ex) { MessageBox.Show("Sürüm güncelleme yapılamadı:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { btnUpdate.Enabled = true; }
        }

        // ------------------------------------------------------------ arka plan görevi sonrası otomatik yenileme
        string ReadStamp() { try { return File.Exists(Paths.StampFile) ? File.ReadAllText(Paths.StampFile) : ""; } catch { return ""; } }

        void CheckStamp()
        {
            if (SyncService.Busy) return;
            string s = ReadStamp();
            if (s == lastStamp) return;
            lastStamp = s;
            try
            {
                Store.Load();
                foreach (var k in new[] { "Maliyet", "Maliyetler", "Calisma", "Urunler", "Kurlar" }) App.Raise("data:" + k);
                App.Raise("offer");
                lblStatus.Text = "  Veriler arka plan görevi ile güncellendi: " + DateTime.Now.ToString("HH:mm:ss");
            }
            catch { }
        }
    }
}
