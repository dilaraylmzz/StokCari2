# Kimlik Doğrulama

Korumalı endpoint’leri kullanmadan önce giriş yapıp JWT erişim token’ı alın.

## Giriş

`POST /api/auth/login` endpoint’ine kullanıcı adı ve parola içeren JSON gönderin. Giriş endpoint’i token gerektirmez. Başarılı yanıt, token’ı ve geçerlilik zamanını (`expiresAt`) içerir.

```json
{
  "username": "kullanici",
  "password": "parola"
}
```

## Token’ı kullanma

Korumalı isteklerde HTTP başlığına şu biçimde ekleyin:

```http
Authorization: Bearer <token>
```

Scalar API Reference ekranında **Authorize** düğmesine basıp token değerini girerek endpoint’leri deneyebilirsiniz. Alan yalnızca token değerini bekliyorsa `Bearer ` önekini ayrıca eklemeyin.

Token süresi dolduğunda yeniden giriş yaparak yeni token alın. Token’ı parola gibi gizli tutun ve herkese açık dokümantasyon örneklerine gerçek token koymayın.
