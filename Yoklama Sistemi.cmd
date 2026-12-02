@echo off
rem K4: Yoklama Sistemi'ni tek tikla baslatir.
rem Baslatici derlenmemisse once derler, sonra YoklamaSistemi.exe'yi acar
rem (o da sunucuyu, kamera ve ogretmen ekranlarini acar).
chcp 65001 >nul
cd /d "%~dp0"
set "EXE=%~dp0Yoklama.Baslatici\bin\Debug\net8.0-windows\YoklamaSistemi.exe"

if not exist "%EXE%" (
    echo Yoklama Sistemi ilk kez hazırlanıyor, lütfen bekleyin...
    echo.
    dotnet build "Yoklama.Baslatici\Yoklama.Baslatici.csproj" -nologo -v q
    if errorlevel 1 (
        echo.
        echo Derleme başarısız oldu. Yukarıdaki hatayı kontrol edin.
        pause
        exit /b 1
    )
)

start "" "%EXE%"
