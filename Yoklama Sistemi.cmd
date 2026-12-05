@echo off
rem Yoklama Sistemi'ni tek tikla baslatir (Windows). macOS icin: "Yoklama Sistemi.command".
rem Baslaticiyi derler (degisiklik yoksa birkac saniye), sonra YoklamaSistemi.exe'yi acar
rem (o da sunucuyu, kamera ve ogretmen ekranlarini acar).
chcp 65001 >nul
cd /d "%~dp0"
set "EXE=%~dp0Yoklama.Baslatici\bin\Debug\net8.0\YoklamaSistemi.exe"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo .NET SDK bulunamadi. https://dotnet.microsoft.com/download adresinden .NET 8 SDK'yi kurun.
    pause
    exit /b 1
)

echo Yoklama Sistemi hazırlanıyor, lütfen bekleyin...
dotnet build "Yoklama.Baslatici\Yoklama.Baslatici.csproj" -nologo -v q
if errorlevel 1 (
    rem Baslatici zaten aciksa dosyasi kilitlidir ve derlenemez; mevcut olan acilir ve "zaten calisiyor" der
    if not exist "%EXE%" (
        echo.
        echo Derleme başarısız oldu. Yukarıdaki hatayı kontrol edin.
        pause
        exit /b 1
    )
)

start "" "%EXE%"
