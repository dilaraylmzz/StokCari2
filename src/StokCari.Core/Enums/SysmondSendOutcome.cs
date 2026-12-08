namespace StokCari.Core.Enums;

/// <summary>SysmondAX'e gönderim isteğinin sonucu.</summary>
public enum SysmondSendOutcome
{
    /// <summary>SysmondAX'te yeni kayıt oluşturuldu.</summary>
    Created = 1,
    /// <summary>SysmondAX'te aynı kodla kayıt zaten vardı; yeniden oluşturulmadı, yalnızca eşleşme kaydedildi.</summary>
    Matched = 2,
    /// <summary>Kayıt daha önce gönderilmişti; hiçbir istek atılmadı.</summary>
    AlreadyLinked = 3,
    /// <summary>İptal edilen fişin SysmondAX'teki işlemesi geri alındı (fiş SysmondAX'te taslağa döndü).</summary>
    Undone = 4,
    /// <summary>Fişin işlemesi daha önce geri alınmıştı; hiçbir istek atılmadı.</summary>
    AlreadyUndone = 5
}
