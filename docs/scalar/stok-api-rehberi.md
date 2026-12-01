# Stok API Rehberi

Stok endpoint’leri stok kartlarını, bakiye kontrolünü ve hareket geçmişini yönetir.

| İşlem | Endpoint | Açıklama |
|---|---|---|
| Listele | `GET /api/stocks` | Stok kartlarını filtreleyip sayfalar |
| Oluştur | `POST /api/stocks` | Şirket kapsamında stok kartı oluşturur |
| Detay | `GET /api/stocks/{id}` | Stok kartı ve güncel bakiyesini getirir |
| Güncelle | `PUT /api/stocks/{id}` | Stok kartı bilgilerini günceller |
| Sil | `DELETE /api/stocks/{id}` | Stok kartını silme akışını başlatır |
| Bakiye kontrolü | `GET /api/stocks/{id}/balance-check` | Kart bakiyesiyle hareketlerden hesaplanan bakiyeyi karşılaştırır |
| Hareket geçmişi | `GET /api/stocks/{id}/transactions` | Giriş/çıkış hareketlerini ve varsa kaynak fişi listeler |

Fiş onayıyla oluşan hareketlerde `receiptId` ve `docNo` üzerinden hangi fişten kaynaklandığı görülebilir. Fişsiz açılış veya düzeltme hareketlerinde bu alanlar boş olabilir.
