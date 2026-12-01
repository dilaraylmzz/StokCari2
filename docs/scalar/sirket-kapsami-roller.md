# Şirket Kapsamı ve Roller

API, kayıtları şirket kapsamına göre sınırlar. Normal kullanıcı token’ı kendi şirketine bağlıdır; şirket kimliği istek gövdesinden seçilmez, kimlik doğrulama bağlamından alınır.

## Şirket başlığı

Şirket kapsamı olmayan yönetici işlemlerinde şirket seçimi gereken endpoint’ler `X-Company-Id` başlığını kullanabilir. Scalar API Reference’ta ilgili endpoint’in parametrelerini kontrol edin. Başlığı sadece endpoint tanımı istiyorsa gönderin.

```http
X-Company-Id: <şirket-guid>
```

## Roller

- **Admin:** Şirket ve kullanıcı yönetimi gibi yönetici işlemlerini yapabilir. Şirket bağlamı gereken işlemlerde hedef şirket belirtilir.
- **User:** Kendi şirketinin kayıtları üzerinde izin verilen işlemleri yapar.

Bir kaydın başka şirkete ait ID’sini kullanmak, şirket sınırlarını aşma yetkisi vermez. Böyle bir istek sunucu tarafından reddedilir.
