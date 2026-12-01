# Fiş Oluşturma ve Onaylama

Fiş oluşturma ile fişin stok/cari hareketlerine dönüşmesi ayrı adımlardır.

## İş akışı

1. Cari hesap, stok kartı ve fiş türüne uygun şirket serisini belirleyin.
2. `POST /api/receipts` ile fişi oluşturun. Bu aşamada fiş `Draft` durumundadır; stok ve cari bakiyeleri değişmez.
3. Yanıttaki fiş `id` değerini saklayın.
4. Fiş bilgilerini kontrol ettikten sonra `POST /api/receipts/{id}/approve` çağrısıyla onaylayın.
5. Onay başarılı olursa sistem fiş numarasını atar, stok ve cari hareketlerini oluşturur ve kart bakiyelerini günceller.

## Fiş serisi

Seri, istekte serbest metin olarak değil şirketin tanımlı serilerinden `receiptSeriesId` ile seçilir. Seri türü fiş türüyle eşleşmelidir. Seri listesini `GET /api/receipt-series` ile alın.

## Onay ve ödeme

Onay, bu API’de fişi kesinleştirip stok ve cari hareketlerini üretir. Ayrı bir ödeme/tahsilat endpoint’i bu akışta yer almaz; onay çağrısı ödeme alındığı anlamına gelmez.

Alış fişi örneği için [Örnek: Alış Fişi Oluşturma](/ornek-alis-fisi) sayfasına bakın.
