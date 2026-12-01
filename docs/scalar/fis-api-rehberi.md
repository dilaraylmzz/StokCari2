# Fiş API Rehberi

Fiş endpoint’leri `Receipts` modülünde bulunur.

| İşlem | Endpoint | Açıklama |
|---|---|---|
| Listele | `GET /api/receipts` | Filtrelenmiş ve sayfalanmış fiş listesi |
| Oluştur | `POST /api/receipts` | Taslak fiş oluşturur; toplamı sunucu hesaplar |
| Getir | `GET /api/receipts/{id}` | Fiş ayrıntısını getirir |
| Güncelle | `PUT /api/receipts/{id}` | Taslak fişin düzenlenebilir alanlarını değiştirir |
| Sil | `DELETE /api/receipts/{id}` | Taslak fiş için silme işlemi |
| Onayla | `POST /api/receipts/{id}/approve` | Fiş numarası ve stok/cari hareketlerini üretir |
| İptal et | `POST /api/receipts/{id}/cancel` | Onaylanmış fişin etkilerini iptal akışına göre geri alır |

Fiş türüne uygun seriyi önce `GET /api/receipt-series` ile alın. İstek ve yanıt alanlarının tam listesi [API Reference](/api-reference) bölümünde yer alır.
