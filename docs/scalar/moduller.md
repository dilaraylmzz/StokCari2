# Modüller

API uçları işlevlerine göre modüllere ayrılır. Her modülün tüm endpoint’leri ve şemaları [API Reference](#/api-reference) bölümünde listelenir.

| Modül | Ne için kullanılır? | Temel uçlar |
|---|---|---|
| Auth | Kullanıcı girişi ve token alma | `POST /api/auth/login` |
| Companies | Şirket kayıtlarını yönetme | `/api/companies` |
| Users | Kullanıcıları yönetme | `/api/users` |
| Accounts | Cari hesap kartlarını ve bakiyelerini yönetme | `/api/accounts` |
| Stocks | Stok kartları, bakiye kontrolü ve hareket geçmişi | `/api/stocks` |
| ReceiptSeries | Şirketin alış/satış fiş serilerini yönetme | `/api/receipt-series` |
| Receipts | Fiş oluşturma, güncelleme, onaylama, iptal ve listeleme | `/api/receipts` |

Korumalı modüller JWT Bearer token ister. Şirket kapsamı ve rol davranışları için [Şirket Kapsamı ve Roller](./sirket-kapsami-roller.md) sayfasına bakın.
