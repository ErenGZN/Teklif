# Teklif Formu v1.2.0 (WinForms, .NET 8)

Harici NuGet paketi yoktur. Gereksinim: Windows + .NET 8 SDK.

## Derleme / çalıştırma
```
cd TeklifApp
dotnet run
# dağıtım için:
dotnet publish -c Release -r win-x64 --self-contained false -o publish
```
Not: Bu kod ortamımda derlenemedi (dotnet yok); ilk derlemede çıkabilecek küçük hataları bana iletirseniz düzeltirim.

## İlk kullanım
1. Ayarlar şifresi: **1234** (Ayarlar > Genel'den değiştirin).
2. Ayarlar > Veri Kaynakları: her kaynak için Excel linkini girin (Kurlar linki varsayılan olarak tahmini yazılmıştır, kendi linkinizi yazın).
3. "Tümünü Güncelle". Sonrasında veriler yerelde hazır tutulur (`%AppData%\TeklifApp`).
4. Ayarlar > Görevler > "Uygula": zamanlanmış görevler Windows Görev Zamanlayıcı'ya yazılır, uygulama kapalıyken de çalışır.

## Sürüm güncelleme
Ayarlar > Genel > "Sürüm güncelleme bağlantısı" alanına şu içerikte bir JSON'un linkini yazın:
`{ "version": "1.0.1", "url": "https://.../TeklifApp.zip", "notes": "Yenilikler" }`
Zip içinde `TeklifApp.exe` ve dosyalar bulunmalıdır (publish klasörünün içeriği).

## Klasörler
- Core: ayarlar, veri deposu/hesaplama, Excel okuyucu, senkronizasyon, zamanlayıcı, görsel, PDF, güncelleme
- UI: ana pencere ve tüm sekmeler
- Assets: varsayılan logo ve silik ikonlar (Excel dosyasından alındı)

## v1.1.0 yenilikleri
- Teklif sayfası Excel tasarımıyla birebir (ekran = PDF = Excel çıktısı), düzenlenebilir hücreler, silik ikonlar/logolar, alt görsel şeridi
- Teklifi Kaydet + Tekliflerim sekmesi; Excel'e Aktar (Teklif + Teklif 2); ürün görsellerini masaüstü klasörüne kaydet
- 5 tema + özel tema + koyu mod; modern butonlar ve hap sekmeler
- Ürünler: ürün ara (kod/ad/tanım), seçili fiyat grubu ayrı renk, Sütun Ayarları şifre ile görünür
- Ayarlar: Görünüm, yeni teklif metni ekleme, Görev Ofisleri (animasyonlu görev izleme)

## Sürüm güncelleme testi
1. `Derle_Kurulumsuz.bat` (veya `Derle.bat`) ile derleyin -> `publish` klasörü
2. `Guncelleme_Paketi_Hazirla.bat` -> `guncelleme\TeklifApp.zip` + `guncelleme\guncelleme.json`
3. Eski sürümü açıp Ayarlar > Genel > "Sürüm güncelleme bağlantısı"na guncelleme.json'un adresini yazın, üstteki "Sürüm" butonuna basın.
   (1.0.0 sürümü yalnızca internet adresi (http/https) okur; 1.1.0 ve sonrası yerel dosya yolunu da okur.)

## v1.2.0 yenilikleri
- 3 form: Kurumsal Satış Formu, Online Satış Formu, SSH Formu (sol üstte uygulama adına tıklayarak geçiş; son form hatırlanır)
- Her formun ayarları, verileri, teklifleri ve görevleri ayrı klasörde (%AppData%\TeklifApp\Profiles\Online, \SSH; Kurumsal eski klasörde)
- Dökümanları İndir (Ayarlar > Genel > Döküman linki/uzantısı)
- Kurumsal: aynı ürün farklı fiyat gruplarıyla ayrı satırlar (Ürünler'de birden fazla grup kutusu işaretlenir)
