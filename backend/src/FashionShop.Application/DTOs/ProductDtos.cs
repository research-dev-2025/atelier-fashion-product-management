using FashionShop.Domain.Enums;

namespace FashionShop.Application.DTOs;

public sealed record ProductQueryParams(
    string? Q = null,
    Guid? CategoryId = null,
    ProductStatus? Status = null,
    string? Brand = null,
    decimal? MinPrice = null,
    decimal? MaxPrice = null,
    string? Size = null,
    string? Color = null,
    bool? InStockOnly = null,
    string? AttributeKey = null,
    string? AttributeValue = null,
    string SortBy = "newest",
    int Page = 1,
    int PageSize = 12);

public sealed record ProductSummaryDto(
    Guid Id,
    string Name,
    string Slug,
    string Brand,
    decimal BasePrice,
    string Currency,
    string Status,
    Guid CategoryId,
    string CategoryName,
    string? PrimaryImageUrl,
    int VariantCount,
    int TotalStock,
    bool HasLowStock,
    uint RowVersion,
    DateTimeOffset UpdatedAt);

public sealed record ProductVariantDto(
    Guid Id,
    string Sku,
    string Size,
    string Color,
    string? ColorHex,
    decimal Price,
    int StockQuantity,
    Dictionary<string, string> Attributes,
    bool IsActive,
    uint RowVersion,
    DateTimeOffset UpdatedAt);

public sealed record ProductImageDto(
    Guid Id,
    string Url,
    string FileName,
    string ContentType,
    long SizeBytes,
    string? AltText,
    int SortOrder,
    bool IsPrimary,
    DateTimeOffset CreatedAt);

public sealed record ProductDetailDto(
    Guid Id,
    string Name,
    string Slug,
    string Brand,
    string? Description,
    decimal BasePrice,
    string Currency,
    string Status,
    Guid CategoryId,
    string CategoryName,
    IReadOnlyList<string> CategoryAttributeSchema,
    Dictionary<string, string> Attributes,
    IReadOnlyList<ProductVariantDto> Variants,
    IReadOnlyList<ProductImageDto> Images,
    uint RowVersion,
    string? CreatedByEmail,
    string? UpdatedByEmail,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record ProductVariantInputDto(
    Guid? Id,
    string Sku,
    string Size,
    string Color,
    string? ColorHex,
    decimal Price,
    int StockQuantity,
    Dictionary<string, string>? Attributes,
    bool IsActive = true);

public sealed record CreateProductRequest(
    string Name,
    string Brand,
    Guid CategoryId,
    string? Description,
    decimal BasePrice,
    string Currency,
    ProductStatus Status,
    Dictionary<string, string>? Attributes,
    IReadOnlyList<ProductVariantInputDto> Variants);

public sealed record UpdateProductRequest(
    string Name,
    string Brand,
    Guid CategoryId,
    string? Description,
    decimal BasePrice,
    string Currency,
    ProductStatus Status,
    Dictionary<string, string>? Attributes,
    IReadOnlyList<ProductVariantInputDto> Variants,
    uint RowVersion);

public sealed record UpdateProductStatusRequest(
    ProductStatus Status,
    uint? RowVersion);

public sealed record AdjustStockRequest(
    int? Delta,
    int? SetQuantity,
    uint? RowVersion);

public sealed record ImageUploadInput(
    Stream Content,
    string FileName,
    string ContentType,
    long Length,
    string? AltText = null);

public sealed record ProductStatsDto(
    int TotalProducts,
    int ActiveProducts,
    int DraftProducts,
    int ArchivedProducts,
    int LowStockProducts);
