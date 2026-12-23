namespace FashionShop.Domain.Entities;

public class ProductVariant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public string Sku { get; set; } = string.Empty;
    public string Size { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public string? ColorHex { get; set; }
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }

    /// <summary>
    /// PostgreSQL JSONB object for variant-specific extensible attributes.
    /// </summary>
    public string AttributesJson { get; set; } = "{}";

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Optimistic Concurrency Token for atomic inventory updates (PostgreSQL xmin).
    /// </summary>
    public uint RowVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
