# Listeleme ve Sayfalama

Liste endpoint’leri çoğunlukla `PagedQuery` parametrelerini URL query string’i üzerinden alır. Örneğin:

```http
GET /api/stocks?pageNumber=1&pageSize=20&search=elma
```

Yaygın parametreler:

| Parametre | Açıklama |
|---|---|
| `pageNumber` | İstenen sayfa; 1’den başlar |
| `pageSize` | Sayfadaki kayıt sayısı; API üst sınırı uygular |
| `search` | Desteklenen alanlarda metin araması |
| `sortBy` | Endpoint’in desteklediği sıralama alanı |
| `descending` | Azalan sıralama isteği |

Fiş listesi ek olarak durum, tür, cari, stok ve tarih aralığı filtrelerini destekleyebilir. Tam parametre adları ve sınırlar için ilgili endpoint’i [API Reference](/api-reference) bölümünde açın.

Yanıtlar `items`, `totalCount`, `pageNumber`, `pageSize` ve `totalPages` alanlarını içeren sayfalı sonuç biçimindedir.
