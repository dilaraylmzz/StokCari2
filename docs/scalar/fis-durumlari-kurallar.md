# Fiş Durumları ve Kurallar

## Durumlar

- **Draft:** Fiş oluşturulmuştur ancak hareketleri henüz bakiyelere işlenmemiştir. Taslak fiş güncellenebilir veya silinebilir.
- **Approved:** Fiş onaylanmıştır. Stok ve cari hareketleri oluşturulmuş, bakiyeler güncellenmiştir. Fiş numarası bu aşamada atanır.
- **Cancelled:** Onaylanmış fiş iptal edilmiştir; sistem ilgili etkileri ters kayıtlarla geri alır.

## Temel kurallar

- Fiş türü `Sale` veya `Purchase` olmalıdır; seçilen seri aynı türe ait olmalıdır.
- Cari hesap, stok ve seri aynı şirket kapsamına ait olmalıdır.
- Miktar ve birim fiyat pozitif olmalıdır; toplam tutar sunucu tarafından hesaplanır.
- Satış onayında mevcut stok miktarı yeterli olmalıdır.
- Onaylanmış fiş doğrudan taslak gibi düzenlenmez; iptal akışı kullanılır.
- Hareket geçmişindeki her fiş kaynaklı kayıt, ilişkili fiş ID’sini taşır. Fişsiz açılış/düzeltme hareketleri ayrıca mümkün olabilir.
