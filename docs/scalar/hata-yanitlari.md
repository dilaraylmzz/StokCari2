# Hata Yanıtları

API hataları genellikle `application/problem+json` biçiminde döner. Doğrulama hatalarında `errors` alanı, geçersiz alanları ve açıklamalarını içerir.

Örnek:

```json
{
  "title": "Doğrulama hatası",
  "status": 400,
  "instance": "/api/receipts",
  "errors": {
    "ReceiptDate": ["Fiş tarihi geçersiz."]
  },
  "correlationId": "..."
}
```

## Sık karşılaşılan durumlar

| HTTP durumu | Genel anlamı |
|---|---|
| 400 | JSON biçimi, alan doğrulaması veya iş kuralı hatası |
| 401 | Token eksik, geçersiz veya süresi dolmuş |
| 403 | Kullanıcının bu işlem için rol/yetkisi yok |
| 404 | İstenen kayıt bulunamadı veya erişilebilir kapsamda değil |
| 409 | Durum çakışması, stok yetersizliği veya benzersizlik çakışması |

Yanıttaki `correlationId` ve `X-Correlation-ID` başlığı destek ekibinin ilgili isteğin loglarını bulmasına yardımcı olur. Bir hata bildirirken bu değeri paylaşın; token veya parola paylaşmayın.
