#!/usr/bin/env bash
# docs/openapi.json dosyasını derlenmiş API'den üretir. Sunucu başlatılmaz, port ve veritabanı gerekmez.
# K3: Yoklama.Panel içinde `npm run api:tipler:dosya` bu dosyayı okur.
#
# Kullanım (repo kökünden ya da herhangi bir yerden):  ./Yoklama.Api/openapi-uret.sh
# Windows'ta Git Bash ile çalışır.
set -euo pipefail

API_KLASORU="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CIKTI="$API_KLASORU/../docs/openapi.json"

cd "$API_KLASORU"
dotnet tool restore >/dev/null
dotnet build -c Release -v q -nologo >/dev/null
dotnet swagger tofile --output "$CIKTI" bin/Release/net8.0/Yoklama.Api.dll v1 >/dev/null

echo "Üretildi: $(cd "$(dirname "$CIKTI")" && pwd)/$(basename "$CIKTI")"
