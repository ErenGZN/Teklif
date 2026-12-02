using System;
using System.Drawing;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>Bilgi sekmesi: görsel ikonlu, modern kullanım kılavuzu.</summary>
    public class InfoView : UserControl
    {
        FlowLayoutPanel flow;

        public InfoView()
        {
            Dock = DockStyle.Fill;
            flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(24, 16, 24, 24) };
            Controls.Add(flow);
            Build();
            Resize += (s, e) => ResizeCards();
            App.Changed += why => { if (why == "theme" && !IsDisposed) { flow.Controls.Clear(); Build(); } };
        }

        void ResizeCards()
        {
            int w = Math.Max(500, flow.ClientSize.Width - flow.Padding.Horizontal - 4);
            foreach (Control c in flow.Controls) c.Width = w;
        }

        void Build()
        {
            var p = Theme.P;
            flow.SuspendLayout();
            flow.Controls.Add(new Label { Text = "📘  Kullanım Kılavuzu", Font = new Font("Segoe UI Semibold", 20f), AutoSize = true, ForeColor = p.Text, Margin = new Padding(0, 0, 0, 4) });
            flow.Controls.Add(new Label { Text = "Uygulamanın tamamı, hangi buton ne işe yarar ve seçimleriniz verileri nereye taşır — tek sayfada.  Sürüm " + AppInfo.Version, Font = Theme.UI, AutoSize = true, ForeColor = p.Sub, Margin = new Padding(0, 0, 0, 14) });

            Card("🚀", "Hızlı Başlangıç — Teklif nasıl hazırlanır?", Color.FromArgb(31, 111, 139),
                "1.  Ürünler sekmesinde istediğiniz ürünlerin başındaki ☑ kutusunu işaretleyin.",
                "2.  Kullanmak istediğiniz fiyat grubunu (Suni Deri / Kumaş Tip-1 / Kumaş Tip-2 / Doğal Deri) ürünün satırında ilgili grubun ☑ kutusundan seçin. Hiçbiri seçilmezse Suni Deri (Tip-1) kullanılır.",
                "3.  Teklif sekmesine geçin: seçtiğiniz ürünler görseli, kodu, tanımı ve liste fiyatıyla otomatik gelir. Miktar, Malzeme, Ürün Grup alanlarını elle yazın, iskonto oranını sağ taraftan girin.",
                "4.  Üstteki Proje Adı, Müşteri, Yetkili ve Satış Yöneticisi bilgilerini doldurun.",
                "5.  \"PDF olarak kaydet\" ile teklifi masaüstüne PDF olarak alın (yalnızca yazdırılan alan çıkar, maliyet ve kar bilgileri çıkmaz).");

            Card("🛒", "Ürünler sekmesi", Color.FromArgb(79, 129, 189),
                "☑ Seç kutusu → ürünü Teklif sekmesine gönderir.   ☑ Grup kutusu → teklifte hangi fiyat grubunun kullanılacağını belirler.",
                "Kur Seçiniz (₺ / $ / €) → tüm fiyat ve maliyetler o günkü kura göre yeniden hesaplanır; kur değeri yanında yazar. $ ve € seçilince Teklif metinleri İngilizce olur.",
                "Faaliyet % ve Nakliye % → \"Nihai Maliyet\" = (Malzeme + İşçilik) + faaliyet + nakliye. Değiştirdiğiniz anda tablo güncellenir.",
                "Ürün kodu ara / Git → yazdığınız koda gider.   Sonraki seçili ▶ → seçili ürünler arasında sırayla gezer.   Seçimleri temizle → teklif için seçilenleri sıfırlar.",
                "⟳ Veri Güncelle → fiyat listesi Excel'inden ürünleri çeker.   💱 Kur Güncelle → güncel kurları alır.   ⚙ Sütun Ayarları → hangi Excel sütunundan hangi verinin geleceğini belirler.");

            Card("📄", "Teklif sekmesi", Color.FromArgb(155, 187, 89),
                "Üst alan: sol/sağ logo, ortada adres, silik ikonlar ve proje/yetkili bilgileri. Logo, adres ve ikonlar Ayarlar'dan değiştirilir.",
                "Orta alan seçilen ürün sayısına göre uzar/kısalır. Liste fiyatı ürün + seçilen fiyat grubundan, İskontolu fiyat = Liste × (1 − iskonto), Toplam = Miktar × İskontolu fiyattır.",
                "Sağdaki koyu başlıklı alan dahilidir: Malzeme ve İşçilik (× miktar), Nihai Maliyet = (Malzeme + İşçilik) × (1 + faaliyet + nakliye + montaj) — oranlar Teklif 2'deki kategori kabullerinden gelir. Kar = Toplam ÷ Nihai Maliyet − 1.",
                "Altta Toplam, KDV, Genel Toplam, Not alanı ve alt görsel/ikon şeridi bulunur (🎞 Alt Görseller ile ekle/sil/sırala). Ekran, PDF ve Excel aynı tasarımı kullanır.",
                "💾 Teklifi Kaydet → Tekliflerim'e kaydeder.   📄 PDF → masaüstüne PDF.   📊 Excel → Teklif + Teklif 2 sayfalarıyla görseller dahil xlsx.   🖼 Görselleri Kaydet → ürün görsellerini masaüstünde klasöre koyar.");

            Card("🗂", "Tekliflerim sekmesi", Color.FromArgb(128, 100, 162),
                "Teklif sekmesinde \"Teklifi Kaydet\" dediğinizde ürünler, görseller, fiyat, maliyet ve iskontolar KAYDEDİLDİĞİ ANKİ değerleriyle saklanır.",
                "Listeden bir teklife tıklayınca altta Teklif sayfasındaki görünümüyle açılır. Düzenle: teklifi Teklif sekmesine alır. Sil, PDF ve Excel işlemleri de buradadır.");

            Card("📊", "Teklif 2 sekmesi", Color.FromArgb(247, 150, 70),
                "Teklifteki ürünleri kategorilerine göre gruplar: toplam adet, tutar, malzeme, işçilik, nihai maliyet ve kar.",
                "Altındaki Kabuller tablosunda kategori bazlı Faaliyet / Nakliye / Montaj oranlarını değiştirirseniz Teklif ve Teklif 2'deki nihai maliyetler ANINDA güncellenir.");

            Card("💱", "Kurlar sekmesi", Color.FromArgb(128, 100, 162),
                "Tarih, USD, EUR, GBP değerleri tutulur. Güncelleme: bağlantıdaki Excel'deki kurlar olduğu gibi yazılır, ardından son tarihten bugüne kadar her gün için TCMB kuru otomatik eklenir (resmi tatil/hafta sonu için önceki gün kuru taşınır).",
                "Sağ üstteki tarih + para birimi seçimiyle istediğiniz günün kurunu görebilirsiniz.");

            Card("🔄", "Veri güncelleme ve veri akışı", Color.FromArgb(31, 111, 139),
                "Maliyet  →  (Ürün kodu, Malzeme, İşçilik)   ⟶   Maliyetler  (M = Malzeme, N = İşçilik sütunları kodla eşleşerek dolar)",
                "Maliyetler  ⟶  Çalışma Dosyası  (4 fiyat grubu için ortalama Malzeme / İşçilik; varyant grubu adları Ayarlar > Fiyat Grupları'ndan değiştirilir)",
                "Çalışma Dosyası + Fiyat listesi  ⟶  Ürünler  (fiyat, malzeme, işçilik, nihai maliyet)   |   Maliyetler  ⟶  Ürünler (kategori)",
                "Hesaplamalar sadece veri güncellenince yapılır ve hazır tutulur; bu yüzden uygulamayı kullanırken bekleme olmaz. Excel'de değişiklik yoksa \"değişiklik yok\" denir ve hiçbir şey yeniden yazılmaz.",
                "Gizli sekmeler (Maliyet, Maliyetler, Çalışma Dosyası) Ayarlar şifresi girilince görünür.");

            Card("⏰", "Görevler (otomatik güncelleme)", Color.FromArgb(192, 80, 77),
                "Ayarlar > Görevler: hangi verinin hangi aralıkta (dakika, saat, gün, hafta, ay) güncelleneceğini seçin ve \"Uygula\"ya basın.",
                "Görevler Windows Görev Zamanlayıcı'ya kaydedilir; uygulama kapalı olsa bile arka planda çalışır (bilgisayarda oturumunuz açıkken). Sonuçlar Ayarlar > Görevler'deki günlükte görünür.");

            Card("⚙", "Ayarlar", Color.FromArgb(100, 110, 122),
                "Şifre ile açılır. Şifre girildiğinde gizli sekmeler ve \"Sütun Ayarları\" butonları görünür; \"Kilitle\" ile tekrar gizlenir.",
                "Genel: uygulama adı/ikonu, logolar, silik ikonlar, görsel linki (link + ürün kodu + .jpg), KDV, sürüm bağlantısı, şifre.",
                "Veri Kaynakları: her Excel bağlantısı, sayfa adı, başlık/veri satırı ve sütun harfleri (ör. Ürün kodu A, Malzeme AB, İşçilik AC).",
                "Fiyat Grupları, Teklif Metinleri (TL / $ / € için ayrı yazılar), Kişiler, Görevler.");

            Card("🌙", "Tema ve Sürüm", Color.FromArgb(45, 52, 64),
                "Ayarlar > Görünüm: 5 hazır tema + 1 özel tema (renk kodlarıyla). 🌙 / ☀ düğmesi seçili tema ile koyu mod arasında geçiş yapar; son durum hatırlanır.",
                "⬆ Sürüm Güncelle: yeni sürüm yayınlanmışsa bilgisayardaki eski sürümü siler, yenisini kurar ve uygulamayı yeniden başlatır. Verileriniz ve ayarlarınız korunur.");
            ResizeCards();
            flow.ResumeLayout();
        }

        void Card(string icon, string title, Color accent, params string[] lines)
        {
            var p = Theme.P;
            var card = new Panel { Height = 40 + lines.Length * 4, BackColor = p.Card, Padding = new Padding(78, 14, 16, 12), Margin = new Padding(0, 0, 0, 12), Tag = "keep" };
            var badge = new Label { Text = icon, Font = new Font("Segoe UI Emoji", 20f), ForeColor = Color.White, BackColor = accent, TextAlign = ContentAlignment.MiddleCenter, Size = new Size(54, 54), Location = new Point(14, 14), Tag = "keep" };
            var lt = new Label { Text = title, Font = new Font("Segoe UI Semibold", 12.5f), ForeColor = p.Text, AutoSize = true, Location = new Point(78, 12), Tag = "keep" };
            var sb = new System.Text.StringBuilder();
            foreach (var l in lines) sb.AppendLine("•  " + l).AppendLine();
            var body = new Label { Text = sb.ToString().TrimEnd(), Font = Theme.UI, ForeColor = p.Sub, AutoSize = false, Location = new Point(78, 44), Tag = "keep" };
            card.Controls.Add(badge); card.Controls.Add(lt); card.Controls.Add(body);
            card.Paint += (s, e) => { using (var br = new SolidBrush(accent)) e.Graphics.FillRectangle(br, 0, 0, 5, card.Height); };
            card.SizeChanged += (s, e) =>
            {
                body.Width = card.Width - 100;
                var sz = TextRenderer.MeasureText(body.Text, body.Font, new Size(body.Width, 0), TextFormatFlags.WordBreak);
                body.Height = sz.Height + 4;
                card.Height = body.Bottom + 16;
            };
            flow.Controls.Add(card);
        }
    }
}
