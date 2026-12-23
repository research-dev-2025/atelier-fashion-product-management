using FashionShop.Domain.Enums;

namespace FashionShop.Domain.Entities;

public class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal BasePrice { get; set; }
    public string Currency { get; set; } = "USD";
    public ProductStatus Status { get; set; } = ProductStatus.Draft;

    /// <summary>
    /// PostgreSQL JSONB object storing extensible fashion attributes
    /// (e.g., {"material": "100% Linen", "fit": "Regular", "collar": "Camp"}).
    /// </summary>
    public string AttributesJson { get; set; } = "{}";

    public bool IsDeleted { get; set; }

    /// <summary>
    /// Optimistic Concurrency Token (mapped to PostgreSQL native xmin system column).
    /// </summary>
    public uint RowVersion { get; set; }

    public Guid? CreatedById { get; set; }
    public User? CreatedBy { get; set; }
    public Guid? UpdatedById { get; set; }
    public User? UpdatedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();
    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
}
