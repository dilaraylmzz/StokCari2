using StokCari.Core.Enums;

namespace StokCari.Core.Entities;

public class Receipt : BaseEntity, ITenantEntity
{
    public Guid CompanyId { get; set; }
    public Guid AccountId { get; set; }
    public Guid StockId { get; set; }
    public ReceiptType Type { get; set; } = ReceiptType.Sale;
    public ReceiptStatus Status { get; set; } = ReceiptStatus.Draft;
    /// <summary>Fişin numara aldığı seri (receipt_series.id). Fiş türüyle aynı türde bir seri olmalıdır.</summary>
    public Guid ReceiptSeriesId { get; set; }
    /// <summary>Seri içindeki sıra numarası (1, 2, 3...).</summary>
    public int Number { get; set; }
    /// <summary>Belge numarası, fiş oluşturulurken "SERİ-NUMARA" olarak üretilir (ör. SAT-3) ve sonradan değişmez.</summary>
    public string DocNo { get; set; } = default!;
    public DateOnly ReceiptDate { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Description { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
}
