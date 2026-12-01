# StokCari — Mevcut Duruma Göre Gereksinim Analizi

**Belge türü:** Mevcut ürün kapsamı (as-is)  
**Son güncelleme:** 26.11.2026  
**Durum:** Kaynak kod ve mevcut API tanımları incelenerek hazırlanmıştır.

## 1. Amaç

StokCari; şirketlerin cari hesaplarını, stok kartlarını ve tek kalemli alış/satış fişlerini yönetmek için geliştirilmiş backend Web API’sidir. Fiş onaylandığında stok ve cari hareketleri oluşturulur ve kart bakiyeleri güncellenir.

Bu belge uygulamanın **şu anki kapsamını** açıklar. Henüz kodlanmamış entegrasyon, ödeme veya e-belge işlevlerini mevcut özellik gibi göstermez.

## 2. Kapsam

### 2.1 Mevcut kapsamda olanlar

- JWT ile kullanıcı girişi ve rol tabanlı erişim.
- Şirket ve şirkete bağlı kullanıcı yönetimi.
- Şirket bazında stok ve cari kartı yönetimi.
- Şirket bazında alış/satış fiş serisi tanımlama ve listeleme.
- Tek stok kalemli taslak alış/satış fişi oluşturma, güncelleme ve silme.
- Taslak fişi onaylama veya onaylı fişi iptal etme.
- Onay/iptal sırasında stok ve cari hareketleri ile bakiyeleri birlikte güncelleme.
- Stok ve cari bakiyesi kontrolü; stok hareket geçmişini listeleme.
- Sayfalama, arama, sıralama ve ilgili listelerde filtreleme.
- Uygulama hatalarını standart Problem Details biçiminde yanıtlama ve istekleri loglama.

### 2.2 Mevcut kapsamda olmayanlar

- Ödeme, tahsilat, kasa veya banka işlemleri.
- Çok kalemli fiş, sipariş veya fatura oluşturma.
- E-fatura/e-irsaliye gönderimi, GİB bağlantısı ve belge sağlayıcısı entegrasyonu.
- Depo bazında stok takibi, barkod, stok varyantı ve fiyat listeleri.
- SysmondAX veya başka bir harici sisteme veri senkronizasyonu.
- Web arayüzü.

Bu işlevler ileride ayrı gereksinim ve tasarım çalışmasıyla eklenebilir; burada mevcut özellik olarak değerlendirilmemiştir.

## 3. Kullanıcılar ve yetkiler

| Rol | Gereksinim |
|---|---|
| **Admin** | Şirket ve kullanıcı yönetimi yapar. Şirket kapsamındaki stok, cari ve fiş işlemleri için hedef şirketi `X-Company-Id` başlığıyla seçebilir. Fiş serisi tanımlayabilir. |
| **User** | Bir şirkete bağlıdır. Şirket bilgisi JWT içindeki claim’den belirlenir; yalnızca kendi şirketinin stok, cari ve fiş verileri üzerinde işlem yapar. Fiş serilerini listeleyebilir, yeni seri tanımlayamaz. |

## 4. Fonksiyonel gereksinimler

### FR-01 — Kimlik doğrulama

1. Kullanıcı, kullanıcı adı ve parola ile giriş yapabilmelidir.
2. Başarılı girişte API, süreli JWT ve son kullanma zamanını döndürmelidir.
3. Korumalı endpoint’ler geçerli `Bearer` token istemelidir.
4. Kimliği doğrulanmayan istek 401; rolü yeterli olmayan istek 403 ile sonuçlanmalıdır.

### FR-02 — Şirket yönetimi

1. Admin şirket kaydı oluşturabilmeli, görüntüleyebilmeli, güncelleyebilmeli ve silme isteği yapabilmelidir.
2. Şirket kaydında kod, ad, isteğe bağlı vergi numarası ve aktiflik bilgisi bulunmalıdır.
3. Aktif kullanıcısı veya taslak fişi bulunan şirketin silinmesi iş kuralına göre engellenmelidir.

### FR-03 — Kullanıcı yönetimi

1. Admin kullanıcı oluşturabilmeli, listeleyebilmeli, görüntüleyebilmeli, güncelleyebilmeli ve silme isteği yapabilmelidir.
2. Normal `User` rolündeki kullanıcı bir şirkete bağlı olmalıdır; `Admin` kullanıcı şirketten bağımsız olabilir.
3. Parola güvenli biçimde hash’lenmeli; API yanıtlarında parola veya parola hash’i dönmemelidir.
4. Kullanıcı aktifliği yönetilebilmelidir.

### FR-04 — Cari hesap yönetimi

1. Yetkili kullanıcı şirket kapsamındaki cari hesapları oluşturabilmeli, listeleyebilmeli, görüntüleyebilmeli, güncelleyebilmeli ve silebilmelidir.
2. Cari kartı kod, ad, tür (`Customer`/`Supplier`), vergi numarası, telefon, e-posta ve adres alanlarını desteklemelidir.
3. Cari listesi sayfalama ve arama desteklemelidir; tür filtresi uygulanabilmelidir.
4. Cari bakiyesi, cari hareketleriyle tutarlı olmalı ve bakiye kontrol endpoint’iyle hesaplanan hareket toplamına karşılaştırılabilmelidir.
5. Hareketi veya sıfır olmayan bakiyesi bulunan cari kartın silinmesi engellenmelidir.

### FR-05 — Stok yönetimi

1. Yetkili kullanıcı şirket kapsamındaki stokları oluşturabilmeli, listeleyebilmeli, görüntüleyebilmeli, güncelleyebilmeli ve silebilmelidir.
2. Stok kartı kod, ad, birim, birim fiyat ve bakiye bilgilerini taşımalıdır.
3. Stok listesi sayfalama ve arama desteklemelidir.
4. Stok bakiyesi, geçerli stok hareketleriyle tutarlı olmalı ve bakiye kontrol endpoint’iyle karşılaştırılabilmelidir.
5. Stok hareket geçmişi tarih, yön ve miktar ile listelenebilmelidir; fişten doğan hareketin fiş bağlantısı ve belge numarası gösterilebilmelidir.
6. Hareketi veya sıfır olmayan bakiyesi bulunan stok kartın silinmesi engellenmelidir.

### FR-06 — Fiş serileri ve belge numarası

1. Admin şirket için `Sale` veya `Purchase` türüne ait seri tanımlayabilmelidir.
2. Yetkili kullanıcı şirketin serilerini listeleyebilmeli ve türe göre filtreleyebilmelidir.
3. Fiş oluşturulurken seçilen seri, aynı şirkete ait ve fişin türüyle uyumlu olmalıdır.
4. Taslak fiş oluşturulurken belge numarası tüketilmemelidir.
5. Fiş onaylandığında serinin sayacı artırılmalı ve `SERİ-NUMARA` biçiminde belge numarası atanmalıdır.
6. Seri ve belge numarası onay sonrasında değişmemelidir; seriler geçmiş fiş numaralarını korumak için silinmez.

### FR-07 — Fiş yaşam döngüsü

1. Fiş `Draft`, `Approved` veya `Cancelled` durumlarından birinde olmalıdır.
2. Taslak fiş oluşturma isteği cari, stok, tür, seri, tarih, miktar ve birim fiyat bilgilerini taşımalıdır. Açıklama isteğe bağlıdır.
3. Fiş tek stok kalemlidir. Toplam tutar miktar × birim fiyat üzerinden iki ondalığa yuvarlanarak hesaplanmalıdır.
4. Taslak oluşturmak, stok veya cari bakiyesini değiştirmemelidir.
5. Yalnızca taslak fiş güncellenebilmeli veya silinebilmelidir. Taslak silme soft delete olarak uygulanmalıdır.
6. Yalnızca taslak fiş onaylanabilmelidir. Onay; stok hareketi, cari hareketi, bakiye güncellemeleri, fiş durumu ve numara atamasını tek veritabanı transaction’ında gerçekleştirmelidir.
7. Satış onayında stok yetersizse işlem reddedilmelidir.
8. Yalnızca onaylı fiş iptal edilebilmelidir. İptalde bakiyeler onay etkisinin tersi kadar güncellenmeli, hareket kayıtları değiştirilmeden fiş `Cancelled` durumuna alınmalıdır.
9. İptal geri alınamaz. İptal sonucu stok bakiyesi negatife düşecekse işlem reddedilmelidir.
10. Fişsiz açılış/düzeltme hareketleri desteklenebilir; bu hareketlerde `ReceiptId` boş olabilir.

### FR-08 — Listeleme ve sayfalama

1. Sayfalı endpoint’lerde varsayılan sayfa numarası 1 ve sayfa boyutu 20 olmalıdır.
2. Sayfa boyutu 1–100 aralığında sınırlandırılmalıdır.
3. İlgili listeler arama, sıralama ve kaynakta tanımlı filtreleri desteklemelidir.
4. Yanıt; kayıtları, toplam kayıt sayısını, sayfa numarasını, sayfa boyutunu ve toplam sayfa sayısını içermelidir.

### FR-09 — Hata yanıtları ve izleme

1. İstek doğrulama hataları 400; kimlik/yetki hataları 401/403; bulunamayan kayıtlar 404; iş kuralı ve eşzamanlılık çakışmaları 409 ile yanıtlanmalıdır.
2. Beklenmeyen hatalar iç sistem ayrıntılarını istemciye sızdırmadan 500 ile yanıtlanmalıdır.
3. Hata ve endpoint logları, istekle ilişkilendirilebilecek bir correlation ID içermelidir. Uygulama gelen `X-Correlation-ID` değerini kabul eder; yoksa ASP.NET Core `TraceIdentifier` değerinden yararlanır.

## 5. Temel iş kuralları

- Her şirketin stok, cari, fiş ve seri verileri diğer şirketlerden ayrılmalıdır.
- Satış fişi stoktan çıkış (`Out`) ve cari borç (`Debit`) hareketi üretir.
- Alış fişi stoğa giriş (`In`) ve cari alacak (`Credit`) hareketi üretir.
- Hareket miktarı/tutarı pozitif tutulur; yön ayrı enum alanıyla belirtilir.
- Onaylanan fişin hareketleri değiştirilemez ve silinemez.
- İptal edilmiş fişe bağlı hareketler geçmişte saklanır ancak geçerli bakiye toplamlarına katılmaz.
- Stok ve cari bakiyeleri eşzamanlı güncellemelerde korunmalıdır; çakışma istemciye 409 olarak bildirilir.
- Kart/listeler için Redis cache kullanılabilir. Redis erişilemiyorsa API veritabanıyla çalışmayı sürdürmelidir.

## 6. Veri kapsamı

Başlıca iş kayıtları:

- `Company`: şirket.
- `User`: kullanıcı, rol ve şirket bağlantısı.
- `Stock`: stok kartı ve saklanan bakiye.
- `Account`: cari kartı ve saklanan bakiye.
- `ReceiptSeries`: şirket ve fiş türüne bağlı seri/sayaç.
- `Receipt`: tek kalemli alış/satış fişi.
- `StockTrans`: stok hareket defteri.
- `ActTrans`: cari hareket defteri.

Stok/cari hareket kayıtları fişten kaynaklanabilir veya fişsiz olabilir. Fişten kaynaklanan hareketin `ReceiptId` bağlantısı, “bu stok hareketini hangi fiş oluşturdu?” sorusunun yanıtıdır.

## 7. Fonksiyonel olmayan gereksinimler ve teknik kısıtlar

- **Platform:** .NET 10 ve ASP.NET Core Web API.
- **Veri erişimi:** Entity Framework Core Code-First ve PostgreSQL.
- **Kimlik güvenliği:** JWT Bearer doğrulaması ve rol tabanlı authorization.
- **Şirket izolasyonu:** tenant kapsamı token/şirket başlığı ve EF Core sorgu filtreleriyle uygulanmalıdır.
- **Eşzamanlılık:** PostgreSQL `xmin`/EF Core concurrency kontrolü kullanılmalıdır.
- **Dayanıklılık:** fiş onayı ve iptali transaction ile tutarlı kalmalıdır; Redis opsiyonel önbellektir.
- **API dokümantasyonu:** OpenAPI/Swagger üzerinden endpoint ve şema bilgisi sunulmalıdır.
- **Test edilebilirlik:** servis, veri bütünlüğü, rol/tenant izolasyonu ve eşzamanlılık davranışları testlerle doğrulanmalıdır.

## 8. Harici entegrasyon için mevcut durum

SysmondAX veya başka bir sistemle entegrasyon henüz bu gereksinim kapsamına dahil edilmiş, uygulanmış bir özellik değildir. Entegrasyon yapılacaksa ayrıca şu kararlar ve gereksinimler yazılmalıdır:

- aktarılacak modüller ve veri yönü;
- SysmondAX kimlik doğrulama/authorization ve şirket erişimleri;
- StokCari–harici sistem ID eşleştirmelerinin saklanması;
- kayıtların hangi alanla eşleştirileceği;
- tekrar gönderim ve güncelleme/çakışma kuralları;
- aktarım sıklığı, hata tekrar politikası ve izleme;
- fiş onayı/numara atamasının hangi sistemde yapılacağı.

Harici sistemin veritabanına doğrudan bağlanma bu belgede öngörülmemiştir; entegrasyon, karşı sistemin sunduğu API sözleşmesine göre tasarlanmalıdır.

## 9. Kabul ölçütleri özeti

Uygulama mevcut kapsam için aşağıdakileri sağlamalıdır:

1. Rol ve şirket sınırlarını aşan veri erişimini engellemek.
2. Geçersiz istekleri anlaşılır hata yanıtlarıyla reddetmek.
3. Taslak fişi bakiyeleri değiştirmeden saklamak.
4. Onayda fiş, numara, iki hareket ve iki kart bakiyesini atomik olarak güncellemek.
5. İptalde bakiyeleri geri almak ve fiş hareketlerini geçersiz saymak.
6. Bakiye kontrolü ile hareket toplamı arasındaki tutarlılığı göstermek.
7. Stok hareket geçmişinde ilgili fiş bağlantısını ve belge numarasını göstermek.
8. Eşzamanlı güncelleme/numara çakışmalarını sessiz veri bozulması yerine açık hata olarak bildirmek.

---

**Not:** Bu belge gereksinim analizi niteliğinde mevcut davranışı özetler; teknik mimariyi değiştirme veya yeni özellik ekleme talimatı değildir. Kaynak kod ile belgenin farklılaştığı durumlarda uygulamanın gerçek davranışı ayrıca doğrulanmalıdır.
