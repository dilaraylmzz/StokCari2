namespace StokCari.Core.Enums;

/// <summary>SysmondAX'e gönderim isteğinin sonucu.</summary>
public enum SysmondSendOutcome
{
    /// <summary>SysmondAX'te yeni kayıt oluşturuldu.</summary>
    Created = 1,
    /// <summary>SysmondAX'te aynı kodla kayıt zaten vardı; yeniden oluşturulmadı, yalnızca eşleşme kaydedildi.</summary>
    Matched = 2,
    /// <summary>Kayıt daha önce gönderilmişti; hiçbir istek atılmadı.</summary>
    AlreadyLinked = 3
}
