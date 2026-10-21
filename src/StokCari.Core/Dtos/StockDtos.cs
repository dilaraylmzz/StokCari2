using System.ComponentModel.DataAnnotations;
using StokCari.Core.Enums;

namespace StokCari.Core.Dtos;

public class StockDto
{
    public Guid Id { get; set; }
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string Unit { get; set; } = default!;
    public decimal UnitPrice { get; set; }
    public decimal Balance { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class StockRequest
{
    [Required, StringLength(50)]
    public string Code { get; set; } = default!;

    [Required, StringLength(200)]
    public string Name { get; set; } = default!;

    [Required, StringLength(20)]
    public string Unit { get; set; } = default!;

    [Range(0.0, 999999999.0)]
    public decimal UnitPrice { get; set; }
}

/// <summary>Saklanan bakiye ile geçerli (Approved) hareket toplamının karşılaştırması.</summary>
public class BalanceCheckDto
{
    public Guid Id { get; set; }
    public decimal StoredBalance { get; set; }
    public decimal CalculatedBalance { get; set; }
    public bool IsConsistent { get; set; }
}

/// <summary>Stok hareket geçmişinin bir satırı: stoğu hangi fişin, hangi yönde ve ne kadar değiştirdiği.</summary>
public class StockTransactionDto
{
    public Guid Id { get; set; }
    public DateOnly TransDate { get; set; }
    public StockDirection Direction { get; set; }
    /// <summary>Her zaman pozitif; yön Direction alanındadır.</summary>
    public decimal Quantity { get; set; }
    /// <summary>Hareketi üreten fiş; fişsiz hareketlerde (açılış, düzeltme) boştur.</summary>
    public Guid? ReceiptId { get; set; }
    public string? DocNo { get; set; }
    public ReceiptType? ReceiptType { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Yalnızca geçerli hareketler listelenir (fişsiz veya onaylı fişe bağlı); iptal edilen fişlerin hareketleri görünmez.</summary>
public class StockTransactionQuery : PagedQuery
{
    [EnumDataType(typeof(StockDirection))]
    public StockDirection? Direction { get; set; }

    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
}
