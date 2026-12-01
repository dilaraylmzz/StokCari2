# StokCari API’ye Başlarken

StokCari API; şirketlerin cari hesaplarını, stok kartlarını, alış ve satış fişlerini ve bunlara bağlı hareket kayıtlarını yönetir. Bu rehber, API’yi kullanmaya başlamak için gereken sırayı gösterir.

## Önerilen başlangıç sırası

1. [Kimlik Doğrulama](/kimlik-dogrulama) sayfasındaki adımlarla giriş yapıp erişim token’ı alın.
2. Kullanıcının erişebildiği cari hesapları, stokları ve fiş serilerini listeleyin.
3. Fiş oluşturma ve onaylama akışını [Fiş Oluşturma ve Onaylama](/fis-olusturma-onaylama) sayfasından izleyin.
4. Endpoint parametreleri, gövdeler ve yanıt şemaları için [API Reference](/api-reference) bölümüne bakın.

## Ortam

Yerel geliştirme adresi, uygulamanın başlatma profiline göre değişebilir. Bu projedeki HTTP profili `http://localhost:5080` adresini kullanır. Swagger/OpenAPI tanımı `GET /swagger/v1/swagger.json` yolunda sunulur.

> Yerel API’yi kullanırken önce uygulamanın çalıştığından ve veritabanı bağlantısının hazır olduğundan emin olun.
