# Yerel Scalar Docs önizlemesi

Bu klasördeki Markdown sayfaları, kökteki `scalar.config.json` ve `docs/scalar-openapi.json` Scalar Docs projesinin yerel kaynaklarıdır.

## Önizlemeyi çalıştırma

Önce API’yi kendi terminalinde çalıştır. Ardından projenin kök klasöründe ayrı bir terminal açıp:

```powershell
npx --yes @scalar/cli project preview .\scalar.config.json
```

CLI’nin yazdırdığı yerel adresi tarayıcıda aç. Varsayılan port `7970`’tir; `http://localhost:5080` ise API’nin kendisidir. Önizleme terminalini kapatmak sunucuyu durdurur.

## API şemasını yenileme

API endpoint’leri değiştiğinde, API çalışırken proje kökünde şu PowerShell komutunu çalıştır:

```powershell
Invoke-RestMethod -Uri 'http://localhost:5080/swagger/v1/swagger.json' |
  ConvertTo-Json -Depth 100 |
  Set-Content -Encoding utf8 .\docs\scalar-openapi.json
```

Bu yalnızca OpenAPI dosyasını günceller. Rehber sayfaları `docs/scalar/` altındaki Markdown dosyalarında düzenlenir. Yerel önizleme, Scalar hesabında yayımlama yapmaz.
