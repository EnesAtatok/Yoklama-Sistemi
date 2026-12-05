#!/bin/bash
# Yoklama Sistemi'ni tek tıkla başlatır (macOS). Windows için: "Yoklama Sistemi.cmd".
# Finder'da çift tıklayın. Açılmazsa Terminal'de: bash "Yoklama Sistemi.command"
#
# Başlatıcıyı derler, sonra açar (o da sunucuyu, kamera ve öğretmen ekranlarını açar).
# Bu Terminal penceresi sistem çalıştığı sürece açık kalır; kapatmayın. Kamera izni de bu
# Terminal adına istenir: ilk açılışta macOS sorarsa "İzin Ver" deyin.

cd "$(dirname "$0")" || exit 1

if ! command -v dotnet >/dev/null 2>&1; then
    # Kurulum paketi dotnet'i buraya koyar; PATH'e eklenmemiş olabilir
    if [ -x /usr/local/share/dotnet/dotnet ]; then
        export PATH="/usr/local/share/dotnet:$PATH"
    else
        echo ".NET SDK bulunamadı. https://dotnet.microsoft.com/download adresinden .NET 8 SDK'yı (macOS) kurun."
        read -r -p "Kapatmak için Enter'a basın..."
        exit 1
    fi
fi

echo "Yoklama Sistemi hazırlanıyor, lütfen bekleyin..."
if ! dotnet build "Yoklama.Baslatici/Yoklama.Baslatici.csproj" -nologo -v q; then
    echo
    echo "Derleme başarısız oldu. Yukarıdaki hatayı kontrol edin."
    read -r -p "Kapatmak için Enter'a basın..."
    exit 1
fi

echo "Yoklama Sistemi çalışıyor. Bu pencereyi kapatmayın; sistemi menü çubuğundaki simgeden kapatabilirsiniz."
exec "Yoklama.Baslatici/bin/Debug/net8.0/YoklamaSistemi"
