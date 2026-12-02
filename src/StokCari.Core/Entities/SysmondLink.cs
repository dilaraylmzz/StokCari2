using StokCari.Core.Enums;

namespace StokCari.Core.Entities;

/// <summary>
/// StokCari kaydı ile SysmondAX'teki karşılığının eşleşmesi. Kayıt SysmondAX'e gönderildiğinde (veya orada aynı kodla
/// bulunduğunda) eklenir; sonraki gönderimlerde aynı kayıt yeniden oluşturulmaz. Mevcut tablolara dokunmamak için ayrı tutulur.
/// </summary>
public class SysmondLink : ICreationAudit, ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CompanyId { get; set; }
    public SysmondEntityType EntityType { get; set; }

    /// <summary>StokCari'deki kaydın ID'si (stok, cari veya fiş).</summary>
    public Guid LocalId { get; set; }

    /// <summary>SysmondAX'in verdiği ID.</summary>
    public Guid SysmondId { get; set; }

    /// <summary>Eşleşmenin kurulduğu (gönderimin yapıldığı) zaman.</summary>
    public DateTime CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
}
