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
            App.Changed += why => { if ((why == "theme" || why == "form") && !IsDisposed) { flow.Controls.Clear(); Build(); } };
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

            if (!App.IsKurumsal) { BuildOther(); ResizeCards(); flow.ResumeLayout(); return; }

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

            Card("🔌", "Veri kaynakları: Excel, XML, JSON, CSV", Color.FromArgb(31, 111, 139),
                "Ayarlar > Veri Kaynakları'nda her kaynak için biçim seçilir. Excel/CSV: sütun harfi. XML: kayıt yolu + her alan için XPath (örn. Code, @id, Prices/Price[@type='list']). JSON: kayıt yolu + alan yolu (örn. data.products, price.list).",
                "🔍 Önizle ilk kayıtları alan eşleşmeleriyle gösterir; 📄 Örnek kayıt kaynağın ham yapısını gösterir — hangi yolu yazacağınızı buradan görürsünüz. API anahtarı gereken kaynaklar için HTTP başlığı eklenebilir.");

            Card("➕", "Özel ürün ekleme", Color.FromArgb(247, 150, 70),
                "Ürünler listesinde olmayan bir ürünü teklife eklemek için Teklif veya Ürünler sekmesindeki \"➕ Özel Ürün Ekle\" butonunu kullanın.",
                "Ürün kodu, tanım, fiyat, malzeme ve işçilik maliyeti, adet ve görsel elle girilir; fiyat ve maliyetler seçtiğiniz para biriminde yazılır ve kur değişince otomatik çevrilir. İstediğiniz kadar özel ürün eklenebilir.",
                "Teklifte özel ürünün kod/tanım alanına tıklayınca düzenleyebilir veya silebilirsiniz. Özel ürünler yalnızca o teklife aittir, Ürünler listesine kaydedilmez; teklif kaydedilince Tekliflerim'de birlikte saklanır.");

            Card("💲", "$ ve € fiyat listeleri", Color.FromArgb(46, 125, 84),
                "Ayarlar > Veri Kaynakları'nda \"Ürünler — $ Fiyat Listesi\" ve \"Ürünler — € Fiyat Listesi\" kaynakları tanımlanabilir (bağlantı + ürün kodu, tanım, G, D, Y, açıklama ve fiyat sütunları — ₺ listesindeki tüm alanlar).",
                "Ürünler sekmesinde $ seçilince ürünün $ listesindeki fiyatı ve tanım/açıklaması, € seçilince € listesindekiler gelir (teklifte de aynı). Malzeme, işçilik ve nihai maliyet her zaman günlük kurla hesaplanır. Liste tanımlı değilse veya ürün listede yoksa ₺ fiyatı günlük kurla çevrilir.");

            Card("🌐", "Ağda ortak kullanım", Color.FromArgb(31, 111, 139),
                "Ayarlar > Genel > Ortak veri klasörü: ağdaki bir klasör (örn. \\\\sunucu\\TeklifVeri) seçilir. Ayarlar, ürün/kur/maliyet verileri ve kayıtlı teklifler bu klasörde tutulur; uygulama ağda ortak bir yerden çalıştırılıyorsa tüm bilgisayarlar aynı verileri otomatik görür.",
                "Aynı anda birden fazla bilgisayar kullanabilir: kayıtlar sırayla ve birbirini ezmeden yazılır, başka bilgisayarın değişiklikleri birkaç saniye içinde ekrana yansır. Çalışılan teklif, para birimi ve tema her bilgisayara özeldir.");

            Card("🖼", "Logo / görsel düzenleme", Color.FromArgb(155, 187, 89),
                "Teklif sekmesinde \"🖼 Logo/Görsel Düzenle\" butonuna basın: logolar, silik görseller, alt şerit görselleri ve ek görseller sürüklenerek taşınır, sağ alt köşeden boyutlandırılır (Ctrl: serbest oran). Düğme \"✔ Düzenlemeyi Bitir\"e dönüşür.",
                "Ayarlar > Görseller: her görseli göster/gizle, opaklığını ayarla, yeni görsel ekle veya sil. Yerleşim ağdaki tüm bilgisayarlarda aynıdır ve PDF çıktısına yansır.");

            Card("📋", "Liste çıktısı ve e-posta", Color.FromArgb(128, 100, 162),
                "Tekliflerim'de \"Liste Excel\" ve \"Liste PDF\" listelenen (filtrelenmiş) tüm teklifleri aynı başlıklar ve durum renkleriyle aktarır.",
                "\"Mail Gönder\": seçili teklifi alıcıyı ve mesajı belirterek PDF eki olarak gönderir. Önce Ayarlar > E-posta'dan SMTP bilgilerini girin.");

            Card("%", "Toplu iskonto", Color.FromArgb(247, 150, 70),
                "Teklif sekmesinin üstündeki \"Toplu iskonto %\" alanına oranı yazıp \"Tümüne Uygula\"ya basın: tüm ürün satırlarının iskonto oranı (SSH formunda bayi iskontosu) otomatik dolar.",
                "Sonrasında istediğiniz satırın iskontosunu tek tek değiştirebilirsiniz. Sonradan eklenen ürünler için \"Tümüne Uygula\"ya tekrar basın. Uygularken tek tek girilmiş iskontolar varsa onay sorulur.");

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

        /// <summary>Online Satış Formu ve SSH formu için kullanım kılavuzu (yalnızca o formda bulunan sekmeler anlatılır).</summary>
        void BuildOther()
        {
            bool ssh = App.IsSsh;
            string ad = App.FormTitle(App.Form);
            flow.Controls.Add(new Label { Text = "ℹ  Bu form: " + ad, Font = new Font("Segoe UI Semibold", 12f), AutoSize = true, ForeColor = Theme.P.Accent, Margin = new Padding(0, 0, 0, 12) });
            if (!ssh)
            {
                Card("🚀", "Hızlı Başlangıç — Online teklif nasıl hazırlanır?", Color.FromArgb(31, 111, 139),
                    "1.  Ürünler sekmesinde istediğiniz ürünlerin ☑ kutusunu işaretleyin (aynı ürünün farklı renk/varyantları ayrı satırlardır).",
                    "2.  Teklif sekmesine geçin: seçilen ürünler görseli, kodu, açıklaması ve rengiyle gelir. Firma adı, yetkili kişi, e-mail ve satış yöneticisini hücrelere tıklayarak yazın.",
                    "3.  Miktarı ve (sağdaki dahili alandan) iskonto oranını girin. Fiyatlar KDV hariç liste fiyatından, KDV ve KDV dahil toplam olarak hesaplanır.",
                    "4.  📄 PDF / 📊 Excel / 🖼 Görseller / 📥 Dökümanlar / 💾 Teklifi Kaydet butonlarını kullanın.");
                Card("🛒", "Ürünler sekmesi", Color.FromArgb(79, 129, 189),
                    "Sütunlar linkteki Excel'in A-H aralığından gelir (Kategori, No, Varyant No, Varyant 2-3, Online Açıklama, Renk, Online Satış Fiyatı). Hangi sütunun nereden geleceği ⚙ Sütun Ayarları ile belirlenir.",
                    "Malzeme ve İşçilik: Varyant No, Maliyet sekmesinde aranır; karşılığındaki malzeme ve işçilik değerleri gelir. Nihai Maliyet = (Malzeme + İşçilik) + Faaliyet % + Nakliye %. Kar = Teklif fiyatı ÷ Nihai maliyet − 1.",
                    "Teklif (KDV hariç, iskontolu) = Satış fiyatı ÷ 1,1 × (1 − İskonto %). Kur seçimi (₺ / $ / €) tüm fiyat ve maliyetleri o günkü kura çevirir.",
                    "Ürün ara: kod, ürün adı, açıklama, renk ve kategoride arar. Sadece seçilenler, Sonraki seçili, Seçimleri temizle, ⟳ Veri Güncelle ve 💱 Kur Güncelle düğmeleri diğer formlarla aynıdır.");
                Card("📄", "Teklif sekmesi", Color.FromArgb(155, 187, 89),
                    "Birim Liste Fiyatı = Satış fiyatı ÷ 1,1;  İskontolu = Liste × (1 − iskonto);  KDV = İskontolu × KDV oranı;  Birim KDV Dahil = İskontolu + KDV;  Genel Toplam = KDV dahil birim × miktar.",
                    "Alttaki Ara Toplam KDV hariçtir; KDV ve Toplam (KDV dahil) ayrı satırlarda yazar. Sağdaki koyu alan dahilidir (PDF'e girmez): Malzeme, İşçilik, Nihai Maliyet, Kar ve altlarında toplamlar.",
                    "Çizgileri kaldır, Alt Görseller, Temizle, Dökümanları İndir ve Görselleri Kaydet işlevleri tüm formlarda aynıdır.");
                Card("🔄", "Veri akışı", Color.FromArgb(31, 111, 139),
                    "Maliyet (Ürün kodu A, Malzeme AB, İşçilik AC)  ⟶  Ürünler sekmesindeki Malzeme ve İşçilik sütunları (Varyant No eşleşmesiyle)",
                    "Linkteki fiyat listesi  ⟶  Ürünler.   Kurlar  ⟶  ₺ / $ / € dönüşümü.   Hesaplamalar sadece veri güncellenince yapılır, ekran her zaman hazırdır.",
                    "Gizli Maliyet sekmesi Ayarlar şifresi girilince görünür. Bu formda Teklif 2, Çalışma Dosyası ve Maliyetler sekmeleri yoktur.");
            }
            else
            {
                Card("🚀", "Hızlı Başlangıç — Teknik servis teklifi nasıl hazırlanır?", Color.FromArgb(31, 111, 139),
                    "1.  Ürünler sekmesinde servis için gereken parçaların ☑ kutusunu işaretleyin.",
                    "2.  Teklif sekmesinde firma adı, yetkili kişi, tel / e-mail ve satış yöneticisini hücrelere tıklayarak yazın; \"Teknik Servis Raporu\" kutusuna rapor metnini girin.",
                    "3.  Her parça için miktarı girin; birim fiyat otomatik hesaplanır. Sağdaki dahili alandan Yönetim / Nakliye / Montaj oranlarını ve satır başına Bayi İskontosunu değiştirebilirsiniz.",
                    "4.  Alttaki İskonto ve KDV oranlarını yazın; Tutar → İskonto → Alt Toplam → KDV → Genel Toplam otomatik hesaplanır.");
                Card("🧮", "Fiyat hesaplama mantığı", Color.FromArgb(247, 150, 70),
                    "Ham Maliyet = Malzeme + İşçilik (Ürünler sekmesindeki I ve J sütunları).",
                    "Nihai Maliyet = Ham + Ham × Yönetim % + Ham × Nakliye % + Ham × Montaj %.",
                    "Kar % = Ham maliyetin düştüğü fiyat aralığına göre belirlenir (Ayarlar > Kabuller: alt sınır, üst sınır, kar oranı — satır ekleyip silebilirsiniz).",
                    "Birim Fiyat = Nihai Maliyet × (1 + Kar %).  Toplam = Birim fiyat × miktar.  Bayi Alış = Birim fiyat × (1 − Bayi iskontosu);  Net Kar = Bayi alış ÷ Nihai − 1.");
                Card("🛒", "Ürünler sekmesi", Color.FromArgb(79, 129, 189),
                    "Parça kodu, tanım, malzeme ve işçilik değerleri linkteki Excel'in E-J aralığından gelir (⚙ Sütun Ayarları ile değiştirilir). Kodsuz satırlar kategori başlığı sayılır.",
                    "Ürün ara: kod, tanım ve kategoride arar. Kur seçimi (₺ / $ / €) fiyatları çevirir. ⟳ Veri Güncelle ve 💱 Kur Güncelle düğmeleri diğer formlarla aynıdır.");
            }
            Card("🔌", "Veri kaynakları: Excel, XML, JSON, CSV", Color.FromArgb(31, 111, 139),
                "Ayarlar > Veri Kaynakları'nda her kaynak için biçim seçilir. Excel/CSV: sütun harfi. XML: kayıt yolu + her alan için XPath (örn. Code, @id, Prices/Price[@type='list']). JSON: kayıt yolu + alan yolu (örn. data.products, price.list).",
                "🔍 Önizle ilk kayıtları alan eşleşmeleriyle gösterir; 📄 Örnek kayıt kaynağın ham yapısını gösterir — hangi yolu yazacağınızı buradan görürsünüz. API anahtarı gereken kaynaklar için HTTP başlığı eklenebilir.");

            Card("➕", "Özel ürün ekleme", Color.FromArgb(247, 150, 70),
                "Ürünler listesinde olmayan bir ürünü teklife eklemek için Teklif veya Ürünler sekmesindeki \"➕ Özel Ürün Ekle\" butonunu kullanın.",
                "Ürün kodu, tanım, fiyat, malzeme ve işçilik maliyeti, adet ve görsel elle girilir; fiyat ve maliyetler seçtiğiniz para biriminde yazılır ve kur değişince otomatik çevrilir. İstediğiniz kadar özel ürün eklenebilir.",
                "Teklifte özel ürünün kod/tanım alanına tıklayınca düzenleyebilir veya silebilirsiniz. Özel ürünler yalnızca o teklife aittir, Ürünler listesine kaydedilmez; teklif kaydedilince Tekliflerim'de birlikte saklanır.");

            Card("💲", "$ ve € fiyat listeleri", Color.FromArgb(46, 125, 84),
                "Ayarlar > Veri Kaynakları'nda \"Ürünler — $ Fiyat Listesi\" ve \"Ürünler — € Fiyat Listesi\" kaynakları tanımlanabilir (bağlantı + ürün kodu, tanım, G, D, Y, açıklama ve fiyat sütunları — ₺ listesindeki tüm alanlar).",
                "Ürünler sekmesinde $ seçilince ürünün $ listesindeki fiyatı ve tanım/açıklaması, € seçilince € listesindekiler gelir (teklifte de aynı). Malzeme, işçilik ve nihai maliyet her zaman günlük kurla hesaplanır. Liste tanımlı değilse veya ürün listede yoksa ₺ fiyatı günlük kurla çevrilir.");

            Card("🌐", "Ağda ortak kullanım", Color.FromArgb(31, 111, 139),
                "Ayarlar > Genel > Ortak veri klasörü: ağdaki bir klasör (örn. \\\\sunucu\\TeklifVeri) seçilir. Ayarlar, ürün/kur/maliyet verileri ve kayıtlı teklifler bu klasörde tutulur; uygulama ağda ortak bir yerden çalıştırılıyorsa tüm bilgisayarlar aynı verileri otomatik görür.",
                "Aynı anda birden fazla bilgisayar kullanabilir: kayıtlar sırayla ve birbirini ezmeden yazılır, başka bilgisayarın değişiklikleri birkaç saniye içinde ekrana yansır. Çalışılan teklif, para birimi ve tema her bilgisayara özeldir.");

            Card("🖼", "Logo / görsel düzenleme", Color.FromArgb(155, 187, 89),
                "Teklif sekmesinde \"🖼 Logo/Görsel Düzenle\" butonuna basın: logolar, silik görseller, alt şerit görselleri ve ek görseller sürüklenerek taşınır, sağ alt köşeden boyutlandırılır (Ctrl: serbest oran). Düğme \"✔ Düzenlemeyi Bitir\"e dönüşür.",
                "Ayarlar > Görseller: her görseli göster/gizle, opaklığını ayarla, yeni görsel ekle veya sil. Yerleşim ağdaki tüm bilgisayarlarda aynıdır ve PDF çıktısına yansır.");

            Card("📋", "Liste çıktısı ve e-posta", Color.FromArgb(128, 100, 162),
                "Tekliflerim'de \"Liste Excel\" ve \"Liste PDF\" listelenen (filtrelenmiş) tüm teklifleri aynı başlıklar ve durum renkleriyle aktarır.",
                "\"Mail Gönder\": seçili teklifi alıcıyı ve mesajı belirterek PDF eki olarak gönderir. Önce Ayarlar > E-posta'dan SMTP bilgilerini girin.");

            Card("%", "Toplu iskonto", Color.FromArgb(247, 150, 70),
                "Teklif sekmesinin üstündeki \"Toplu iskonto %\" alanına oranı yazıp \"Tümüne Uygula\"ya basın: tüm ürün satırlarının iskonto oranı (SSH formunda bayi iskontosu) otomatik dolar.",
                "Sonrasında istediğiniz satırın iskontosunu tek tek değiştirebilirsiniz. Sonradan eklenen ürünler için \"Tümüne Uygula\"ya tekrar basın. Uygularken tek tek girilmiş iskontolar varsa onay sorulur.");

            Card("🗂", "Tekliflerim ve Kurlar", Color.FromArgb(128, 100, 162),
                "Tekliflerim: kaydedilen teklifler, kayıt anındaki fiyat ve maliyetleriyle listelenir; tıklayınca Teklif görünümüyle açılır. Düzenle / Sil / PDF / Excel işlemleri buradadır. Her formun teklifleri ayrı tutulur.",
                "Kurlar: Tarih, USD, EUR, GBP. Link güncellemesi + her gün için TCMB kuru otomatik eklenir. Kurlar sekmesi tüm formlarda aynı çalışır.");
            Card("⏰", "Görevler ve Ayarlar", Color.FromArgb(192, 80, 77),
                "Ayarlar şifre ile açılır; şifre girilince gizli sekmeler ve Sütun Ayarları butonları görünür. Bu forma ait veri bağlantıları, görsel/döküman linkleri, metinler, kişiler ve görevler Ayarlar'da düzenlenir.",
                "Görevler (Ayarlar > Görevler) bu forma özeldir ve uygulama kapalıyken de Windows Görev Zamanlayıcı ile çalışır. Görev Ofisleri sayfası görevleri animasyonla izler.");
            Card("🔀", "Form seçimi, tema ve sürüm", Color.FromArgb(45, 52, 64),
                "Sol üstteki uygulama adına tıklayarak Kurumsal Satış Formu / Online Satış Formu / SSH Formu arasında geçiş yapın. Uygulama en son kullandığınız formla açılır; her formun verileri, ayarları ve teklifleri ayrıdır.",
                "🌙 / ☀ düğmesi seçili tema ile koyu mod arasında geçer. ⬆ Sürüm butonu yeni sürüm varsa kurar.");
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
