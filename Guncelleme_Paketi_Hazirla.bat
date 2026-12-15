@echo off
setlocal
cd /d "%~dp0"
title Teklif Formu - Guncelleme Paketi Hazirla
rem Kullanim: Derle_Kurulumsuz.bat ile once publish klasorunu uretin (veya Derle.bat), sonra bu dosyayi calistirin.
rem Uretilen dosyalar: guncelleme\TeklifApp.zip ve guncelleme\guncelleme.json

if not exist "publish\TeklifApp.exe" (
    echo [HATA] publish\TeklifApp.exe yok. Once Derle_Kurulumsuz.bat veya Derle.bat calistirin.
    pause & exit /b 1
)

set "SURUM=1.6.1"
set /p SURUM=Yeni surum numarasi [%SURUM%]: 
set "NOTLAR=Coklu form (Kurumsal, Online, SSH), dokuman indirme, ayni urunden coklu fiyat grubu."
set /p NOTLAR=Surum notlari [varsayilan]: 

echo.
echo Zip dosyasinin internet adresi (URL) varsa yazin. Bos birakirsaniz yerel dosya yolu kullanilir
echo (yerel yol SADECE 1.1.0 ve sonrasi surumlerde calisir).
set "URL="
set /p URL=Zip URL [bos = yerel]: 

if not exist guncelleme mkdir guncelleme
if exist guncelleme\TeklifApp.zip del /q guncelleme\TeklifApp.zip
powershell -NoProfile -Command "Compress-Archive -Path '%~dp0publish\*' -DestinationPath '%~dp0guncelleme\TeklifApp.zip' -Force"
if not exist guncelleme\TeklifApp.zip ( echo [HATA] Zip olusmadi. & pause & exit /b 1 )

if "%URL%"=="" set "URL=%~dp0guncelleme\TeklifApp.zip"
set "URLJ=%URL:\=\\%"
> guncelleme\guncelleme.json echo { "version": "%SURUM%", "url": "%URLJ%", "notes": "%NOTLAR%" }

echo.
echo ==========================================================
echo  Hazir:  %~dp0guncelleme\TeklifApp.zip
echo          %~dp0guncelleme\guncelleme.json
echo.
echo  Uygulamada: Ayarlar ^> Genel ^> "Surum guncelleme baglantisi" alanina
echo  guncelleme.json yolunu (veya internet adresini) yazin, sonra ust bardaki
echo  "Surum" butonuna basin.
echo ==========================================================
pause
endlocal
