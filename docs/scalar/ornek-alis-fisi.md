# Örnek: Alış Fişi Oluşturma

Bu örnek, mevcut bir cari hesap ve stok kartıyla taslak alış fişi oluşturmayı ve ardından onaylamayı gösterir. Örnek GUID’ler yerine kendi API yanıtlarınızdan aldığınız gerçek ID’leri kullanın.

## 1. Gerekli ID’leri alın

- `GET /api/accounts` yanıtından cari hesabın `id` değerini alın.
- `GET /api/stocks` yanıtından stok kartının `id` değerini alın.
- `GET /api/receipt-series` yanıtından türü `Purchase` olan serinin `id` değerini alın.

Bu korumalı isteklerde `Authorization: Bearer <token>` gönderin.

## 2. Taslak alış fişi oluşturun

`POST /api/receipts` isteği:

```json
{
  "accountId": "<cari-id>",
  "stockId": "<stok-id>",
  "type": "Purchase",
  "receiptSeriesId": "<alis-serisi-id>",
  "receiptDate": "2026-11-23",
  "quantity": 10,
  "unitPrice": 20,
  "description": "Örnek alış fişi"
}
```

Başarılı yanıt `201` döner. `status` değeri `Draft` olur; bu aşamada `number` ve `docNo` henüz boş olabilir. Yanıttaki `id` değerini not edin.

## 3. Fişi onaylayın

`POST /api/receipts/{id}/approve` çağrısında `{id}` yerine oluşturma yanıtındaki fiş ID’sini koyun. Onaydan sonra fiş numarası ve belge numarası atanır; örneğin `ALS-1`. Stok hareketi `GET /api/stocks/{id}/transactions` geçmişinde, fiş bağlantısı ve belge numarasıyla görünür.

Bu işlem bir ödeme/tahsilat çağrısı değildir.
