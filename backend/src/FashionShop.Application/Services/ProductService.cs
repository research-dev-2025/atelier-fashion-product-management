using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FashionShop.Application.Common;
using FashionShop.Application.DTOs;
using FashionShop.Application.Interfaces;
using FashionShop.Domain.Entities;
using FashionShop.Domain.Enums;
using FashionShop.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FashionShop.Application.Services;

public sealed record CreateProductResult(ProductDetailDto Product, bool IsIdempotentReplay);

public interface IProductService
{
    Task<PagedResult<ProductSummaryDto>> GetProductsAsync(ProductQueryParams query, CancellationToken ct = default);
    Task<ProductStatsDto> GetStatsAsync(CancellationToken ct = default);
    Task<ProductDetailDto> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<CreateProductResult> CreateAsync(CreateProductRequest request, string? idempotencyKey, CancellationToken ct = default);
    Task<ProductDetailDto> UpdateAsync(Guid id, UpdateProductRequest request, uint? ifMatchVersion, CancellationToken ct = default);
    Task<ProductDetailDto> UpdateStatusAsync(Guid id, UpdateProductStatusRequest request, uint? ifMatchVersion, CancellationToken ct = default);
    Task<ProductVariantDto> AdjustStockAsync(Guid productId, Guid variantId, AdjustStockRequest request, uint? ifMatchVersion, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ProductImageDto>> UploadImagesAsync(Guid productId, IReadOnlyList<ImageUploadInput> files, CancellationToken ct = default);
    Task<ProductImageDto> SetPrimaryImageAsync(Guid productId, Guid imageId, CancellationToken ct = default);
    Task DeleteImageAsync(Guid productId, Guid imageId, CancellationToken ct = default);
}

public sealed class ProductService(
    IApplicationDbContext db,
    ICacheService cache,
    IFileStorageService fileStorage,
    ICurrentUserService currentUser,
    IValidator<ProductQueryParams> queryValidator,
    IValidator<CreateProductRequest> createValidator,
    IValidator<UpdateProductRequest> updateValidator,
    IValidator<UpdateProductStatusRequest> statusValidator,
    IValidator<AdjustStockRequest> stockValidator,
    ILogger<ProductService> logger) : IProductService
{
    private const string ProductCacheNamespace = "products";
    private const string CategoryCacheNamespace = "categories";
    private const int LowStockThreshold = 5;
    private const int MaxImagesPerProduct = 10;
    private const long DefaultMaxImageBytes = 5 * 1024 * 1024; // 5 MB

    private sealed record CachedIdempotencyEntry(string PayloadHash, ProductDetailDto Product);

    public async Task<PagedResult<ProductSummaryDto>> GetProductsAsync(ProductQueryParams query, CancellationToken ct = default)
    {
        await queryValidator.ValidateAndThrowAsync(query, ct);

        var version = await cache.GetVersionAsync(ProductCacheNamespace, ct);
        var queryHash = ComputeHash(JsonSerializer.Serialize(query));
        var cacheKey = $"{ProductCacheNamespace}:list:v{version}:{queryHash}";

        var cached = await cache.GetAsync<PagedResult<ProductSummaryDto>>(cacheKey, ct);
        if (cached is not null)
            return cached;

        var q = db.Products.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var term = query.Q.Trim().ToLowerInvariant();
            q = q.Where(p =>
                p.Name.ToLower().Contains(term) ||
                p.Brand.ToLower().Contains(term) ||
                p.Slug.ToLower().Contains(term) ||
                p.Variants.Any(v => v.Sku.ToLower().Contains(term)));
        }

        if (query.CategoryId.HasValue)
            q = q.Where(p => p.CategoryId == query.CategoryId.Value);

        if (query.Status.HasValue)
            q = q.Where(p => p.Status == query.Status.Value);

        if (!string.IsNullOrWhiteSpace(query.Brand))
        {
            var brand = query.Brand.Trim().ToLowerInvariant();
            q = q.Where(p => p.Brand.ToLower() == brand);
        }

        if (query.MinPrice.HasValue)
            q = q.Where(p => p.BasePrice >= query.MinPrice.Value);

        if (query.MaxPrice.HasValue)
            q = q.Where(p => p.BasePrice <= query.MaxPrice.Value);

        if (!string.IsNullOrWhiteSpace(query.Size))
        {
            var size = query.Size.Trim().ToLowerInvariant();
            q = q.Where(p => p.Variants.Any(v => v.IsActive && v.Size.ToLower() == size));
        }

        if (!string.IsNullOrWhiteSpace(query.Color))
        {
            var color = query.Color.Trim().ToLowerInvariant();
            q = q.Where(p => p.Variants.Any(v => v.IsActive && v.Color.ToLower().Contains(color)));
        }

        if (query.InStockOnly == true)
            q = q.Where(p => p.Variants.Any(v => v.IsActive && v.StockQuantity > 0));

        q = (query.SortBy?.ToLowerInvariant()) switch
        {
            "price_asc" => q.OrderBy(p => p.BasePrice).ThenByDescending(p => p.CreatedAt),
            "price_desc" => q.OrderByDescending(p => p.BasePrice).ThenByDescending(p => p.CreatedAt),
            "name_asc" => q.OrderBy(p => p.Name),
            _ => q.OrderByDescending(p => p.CreatedAt)
        };

        // If dynamic JSONB attribute filtering is requested, apply exact/contains attribute match cleanly.
        if (!string.IsNullOrWhiteSpace(query.AttributeKey))
        {
            var attrKey = query.AttributeKey.Trim();
            var attrVal = query.AttributeValue?.Trim();

            var projectedAll = await q
                .Select(p => new
                {
                    p.AttributesJson,
                    Summary = new ProductSummaryDto(
                        p.Id,
                        p.Name,
                        p.Slug,
                        p.Brand,
                        p.BasePrice,
                        p.Currency,
                        p.Status.ToString(),
                        p.CategoryId,
                        p.Category.Name,
                        p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).Select(i => i.Url).FirstOrDefault(),
                        p.Variants.Count,
                        p.Variants.Sum(v => v.StockQuantity),
                        p.Variants.Any(v => v.IsActive && v.StockQuantity <= LowStockThreshold),
                        p.RowVersion,
                        p.UpdatedAt)
                })
                .ToListAsync(ct);

            var matched = projectedAll
                .Where(row =>
                {
                    var attrs = JsonHelper.ParseAttributes(row.AttributesJson);
                    var found = attrs.FirstOrDefault(kv => kv.Key.Equals(attrKey, StringComparison.OrdinalIgnoreCase));
                    if (string.IsNullOrEmpty(found.Key)) return false;
                    return string.IsNullOrWhiteSpace(attrVal) ||
                           found.Value.Contains(attrVal, StringComparison.OrdinalIgnoreCase);
                })
                .Select(row => row.Summary)
                .ToList();

            var pagedAttr = PagedResult<ProductSummaryDto>.Create(
                matched.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList(),
                query.Page,
                query.PageSize,
                matched.Count);

            await cache.SetAsync(cacheKey, pagedAttr, TimeSpan.FromMinutes(2), ct);
            return pagedAttr;
        }

        var totalCount = await q.CountAsync(ct);

        var items = await q
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(p => new ProductSummaryDto(
                p.Id,
                p.Name,
                p.Slug,
                p.Brand,
                p.BasePrice,
                p.Currency,
                p.Status.ToString(),
                p.CategoryId,
                p.Category.Name,
                p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).Select(i => i.Url).FirstOrDefault(),
                p.Variants.Count,
                p.Variants.Sum(v => v.StockQuantity),
                p.Variants.Any(v => v.IsActive && v.StockQuantity <= LowStockThreshold),
                p.RowVersion,
                p.UpdatedAt))
            .ToListAsync(ct);

        var paged = PagedResult<ProductSummaryDto>.Create(items, query.Page, query.PageSize, totalCount);
        await cache.SetAsync(cacheKey, paged, TimeSpan.FromMinutes(2), ct);
        return paged;
    }

    public async Task<ProductStatsDto> GetStatsAsync(CancellationToken ct = default)
    {
        var version = await cache.GetVersionAsync(ProductCacheNamespace, ct);
        var cacheKey = $"{ProductCacheNamespace}:stats:v{version}";

        var cached = await cache.GetAsync<ProductStatsDto>(cacheKey, ct);
        if (cached is not null)
            return cached;

        var total = await db.Products.AsNoTracking().CountAsync(ct);
        var active = await db.Products.AsNoTracking().CountAsync(p => p.Status == ProductStatus.Active, ct);
        var draft = await db.Products.AsNoTracking().CountAsync(p => p.Status == ProductStatus.Draft, ct);
        var archived = await db.Products.AsNoTracking().CountAsync(p => p.Status == ProductStatus.Archived, ct);
        var lowStock = await db.Products.AsNoTracking()
            .CountAsync(p => p.Variants.Any(v => v.IsActive && v.StockQuantity <= LowStockThreshold), ct);

        var stats = new ProductStatsDto(total, active, draft, archived, lowStock);
        await cache.SetAsync(cacheKey, stats, TimeSpan.FromMinutes(2), ct);
        return stats;
    }

    public async Task<ProductDetailDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var cacheKey = DetailCacheKey(id);
        var cached = await cache.GetAsync<ProductDetailDto>(cacheKey, ct);
        if (cached is not null)
            return cached;

        var dto = await LoadDetailDtoAsync(id, ct)
            ?? throw new NotFoundException("Product", id);

        await cache.SetAsync(cacheKey, dto, TimeSpan.FromMinutes(5), ct);
        return dto;
    }

    public async Task<CreateProductResult> CreateAsync(CreateProductRequest request, string? idempotencyKey, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);

        string? idempotencyCacheKey = null;
        string? payloadHash = null;

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var trimmedKey = idempotencyKey.Trim();
            if (trimmedKey.Length > 128)
                throw new BusinessRuleException("Idempotency-Key header cannot exceed 128 characters.");

            idempotencyCacheKey = $"idempotency:create-product:{trimmedKey}";
            payloadHash = ComputeHash(JsonSerializer.Serialize(request));

            var existingEntry = await cache.GetAsync<CachedIdempotencyEntry>(idempotencyCacheKey, ct);
            if (existingEntry is not null)
            {
                if (!string.Equals(existingEntry.PayloadHash, payloadHash, StringComparison.Ordinal))
                {
                    throw new ConflictException(
                        "This Idempotency-Key was already used with a different request payload.",
                        "idempotency_payload_mismatch");
                }

                logger.LogInformation("Returning idempotent replay for product {ProductId}", existingEntry.Product.Id);
                return new CreateProductResult(existingEntry.Product, IsIdempotentReplay: true);
            }
        }

        var categoryExists = await db.Categories.AsNoTracking().AnyAsync(c => c.Id == request.CategoryId, ct);
        if (!categoryExists)
            throw new NotFoundException("Category", request.CategoryId);

        var normalizedSkus = request.Variants.Select(v => v.Sku.Trim().ToUpperInvariant()).ToList();
        var duplicateSku = await db.ProductVariants
            .AsNoTracking()
            .Where(v => normalizedSkus.Contains(v.Sku))
            .Select(v => v.Sku)
            .FirstOrDefaultAsync(ct);

        if (duplicateSku is not null)
            throw new ConflictException($"SKU '{duplicateSku}' already exists.", "duplicate_sku");

        var slug = await EnsureUniqueSlugAsync(SlugGenerator.Generate(request.Name), null, ct);
        var now = DateTimeOffset.UtcNow;

        var product = new Product
        {
            Id = Guid.NewGuid(),
            CategoryId = request.CategoryId,
            Name = request.Name.Trim(),
            Slug = slug,
            Brand = request.Brand.Trim(),
            Description = request.Description?.Trim(),
            BasePrice = request.BasePrice,
            Currency = request.Currency.Trim().ToUpperInvariant(),
            Status = request.Status,
            AttributesJson = JsonHelper.SerializeAttributes(request.Attributes),
            IsDeleted = false,
            CreatedById = currentUser.UserId,
            UpdatedById = currentUser.UserId,
            CreatedAt = now,
            UpdatedAt = now,
            Variants = request.Variants.Select(v => new ProductVariant
            {
                Id = Guid.NewGuid(),
                Sku = v.Sku.Trim().ToUpperInvariant(),
                Size = v.Size.Trim(),
                Color = v.Color.Trim(),
                ColorHex = string.IsNullOrWhiteSpace(v.ColorHex) ? null : v.ColorHex.Trim().ToUpperInvariant(),
                Price = v.Price,
                StockQuantity = v.StockQuantity,
                AttributesJson = JsonHelper.SerializeAttributes(v.Attributes),
                IsActive = v.IsActive,
                CreatedAt = now,
                UpdatedAt = now
            }).ToList()
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await InvalidateProductCachesAsync(product.Id, bumpCategories: true, ct);

        var detail = await LoadDetailDtoAsync(product.Id, ct)
            ?? throw new NotFoundException("Product", product.Id);

        if (idempotencyCacheKey is not null && payloadHash is not null)
        {
            await cache.SetAsync(idempotencyCacheKey, new CachedIdempotencyEntry(payloadHash, detail), TimeSpan.FromMinutes(15), ct);
        }

        logger.LogInformation(
            "Created product {ProductId} ({Slug}) with {VariantCount} variants by user {UserId}",
            product.Id, product.Slug, product.Variants.Count, currentUser.UserId);

        return new CreateProductResult(detail, IsIdempotentReplay: false);
    }

    public async Task<ProductDetailDto> UpdateAsync(Guid id, UpdateProductRequest request, uint? ifMatchVersion, CancellationToken ct = default)
    {
        await updateValidator.ValidateAndThrowAsync(request, ct);

        var expectedVersion = ifMatchVersion ?? request.RowVersion;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var product = await db.Products
            .Include(p => p.Variants)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (product is null)
            throw new NotFoundException("Product", id);

        if (product.RowVersion != expectedVersion)
        {
            logger.LogWarning(
                "Optimistic concurrency conflict on product {ProductId}: expected v{Expected}, actual v{Actual}",
                id, expectedVersion, product.RowVersion);
            throw new ConcurrencyConflictException("Product", product.RowVersion);
        }

        if (product.CategoryId != request.CategoryId)
        {
            var categoryExists = await db.Categories.AsNoTracking().AnyAsync(c => c.Id == request.CategoryId, ct);
            if (!categoryExists)
                throw new NotFoundException("Category", request.CategoryId);
        }

        // Check SKU uniqueness against other products
        var incomingSkus = request.Variants.Select(v => v.Sku.Trim().ToUpperInvariant()).ToList();
        var conflictingSku = await db.ProductVariants
            .AsNoTracking()
            .Where(v => v.ProductId != id && incomingSkus.Contains(v.Sku))
            .Select(v => v.Sku)
            .FirstOrDefaultAsync(ct);

        if (conflictingSku is not null)
            throw new ConflictException($"SKU '{conflictingSku}' is already used by another product.", "duplicate_sku");

        var now = DateTimeOffset.UtcNow;
        var previousCategoryId = product.CategoryId;
        var trimmedName = request.Name.Trim();

        if (!string.Equals(product.Name, trimmedName, StringComparison.Ordinal))
        {
            product.Slug = await EnsureUniqueSlugAsync(SlugGenerator.Generate(trimmedName), product.Id, ct);
        }

        product.CategoryId = request.CategoryId;
        product.Name = trimmedName;
        product.Brand = request.Brand.Trim();
        product.Description = request.Description?.Trim();
        product.BasePrice = request.BasePrice;
        product.Currency = request.Currency.Trim().ToUpperInvariant();
        product.Status = request.Status;
        product.AttributesJson = JsonHelper.SerializeAttributes(request.Attributes);
        product.UpdatedById = currentUser.UserId;
        product.UpdatedAt = now;

        // Enforce DB-level concurrency check as well (protects against race between SELECT and UPDATE)
        db.Entry(product).Property(p => p.RowVersion).OriginalValue = expectedVersion;

        // Synchronize variants
        var existingById = product.Variants.ToDictionary(v => v.Id);
        var incomingIds = new HashSet<Guid>();

        foreach (var input in request.Variants)
        {
            var normalizedSku = input.Sku.Trim().ToUpperInvariant();
            if (input.Id.HasValue && existingById.TryGetValue(input.Id.Value, out var existing))
            {
                incomingIds.Add(existing.Id);
                existing.Sku = normalizedSku;
                existing.Size = input.Size.Trim();
                existing.Color = input.Color.Trim();
                existing.ColorHex = string.IsNullOrWhiteSpace(input.ColorHex) ? null : input.ColorHex.Trim().ToUpperInvariant();
                existing.Price = input.Price;
                existing.StockQuantity = input.StockQuantity;
                existing.AttributesJson = JsonHelper.SerializeAttributes(input.Attributes);
                existing.IsActive = input.IsActive;
                existing.UpdatedAt = now;
            }
            else
            {
                var created = new ProductVariant
                {
                    Id = Guid.NewGuid(),
                    ProductId = product.Id,
                    Sku = normalizedSku,
                    Size = input.Size.Trim(),
                    Color = input.Color.Trim(),
                    ColorHex = string.IsNullOrWhiteSpace(input.ColorHex) ? null : input.ColorHex.Trim().ToUpperInvariant(),
                    Price = input.Price,
                    StockQuantity = input.StockQuantity,
                    AttributesJson = JsonHelper.SerializeAttributes(input.Attributes),
                    IsActive = input.IsActive,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                db.ProductVariants.Add(created);
            }
        }

        var toRemove = product.Variants.Where(v => !incomingIds.Contains(v.Id)).ToList();
        if (toRemove.Count > 0)
            db.ProductVariants.RemoveRange(toRemove);

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            var latestVersion = await db.Products.AsNoTracking().Where(p => p.Id == id).Select(p => (uint?)p.RowVersion).FirstOrDefaultAsync(ct);
            throw new ConcurrencyConflictException("Product", latestVersion);
        }

        await InvalidateProductCachesAsync(product.Id, bumpCategories: previousCategoryId != product.CategoryId, ct);

        logger.LogInformation("Updated product {ProductId} by user {UserId}", product.Id, currentUser.UserId);
        return await GetByIdAsync(product.Id, ct);
    }

    public async Task<ProductDetailDto> UpdateStatusAsync(Guid id, UpdateProductStatusRequest request, uint? ifMatchVersion, CancellationToken ct = default)
    {
        await statusValidator.ValidateAndThrowAsync(request, ct);

        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
            throw new NotFoundException("Product", id);

        var expectedVersion = ifMatchVersion ?? request.RowVersion;
        if (expectedVersion.HasValue)
        {
            if (product.RowVersion != expectedVersion.Value)
                throw new ConcurrencyConflictException("Product", product.RowVersion);

            db.Entry(product).Property(p => p.RowVersion).OriginalValue = expectedVersion.Value;
        }

        product.Status = request.Status;
        product.UpdatedById = currentUser.UserId;
        product.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            var latestVersion = await db.Products.AsNoTracking().Where(p => p.Id == id).Select(p => (uint?)p.RowVersion).FirstOrDefaultAsync(ct);
            throw new ConcurrencyConflictException("Product", latestVersion);
        }

        await InvalidateProductCachesAsync(id, bumpCategories: false, ct);
        logger.LogInformation("Changed status of product {ProductId} to {Status} by user {UserId}", id, request.Status, currentUser.UserId);

        return await GetByIdAsync(id, ct);
    }

    public async Task<ProductVariantDto> AdjustStockAsync(Guid productId, Guid variantId, AdjustStockRequest request, uint? ifMatchVersion, CancellationToken ct = default)
    {
        await stockValidator.ValidateAndThrowAsync(request, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var variant = await db.ProductVariants
            .Include(v => v.Product)
            .FirstOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId, ct);

        if (variant is null)
            throw new NotFoundException("ProductVariant", variantId);

        var expectedVersion = ifMatchVersion ?? request.RowVersion;
        if (expectedVersion.HasValue)
        {
            if (variant.RowVersion != expectedVersion.Value)
                throw new ConcurrencyConflictException("ProductVariant", variant.RowVersion);

            db.Entry(variant).Property(v => v.RowVersion).OriginalValue = expectedVersion.Value;
        }

        var oldStock = variant.StockQuantity;
        var nextStock = request.SetQuantity.HasValue
            ? request.SetQuantity.Value
            : oldStock + request.Delta!.Value;

        if (nextStock < 0)
        {
            throw new BusinessRuleException(
                $"Insufficient stock for SKU '{variant.Sku}'. Current stock is {oldStock}, cannot result in {nextStock}.",
                "insufficient_stock");
        }

        var now = DateTimeOffset.UtcNow;
        variant.StockQuantity = nextStock;
        variant.UpdatedAt = now;
        variant.Product.UpdatedAt = now;
        variant.Product.UpdatedById = currentUser.UserId;

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            var latestVersion = await db.ProductVariants.AsNoTracking().Where(v => v.Id == variantId).Select(v => (uint?)v.RowVersion).FirstOrDefaultAsync(ct);
            throw new ConcurrencyConflictException("ProductVariant", latestVersion);
        }

        await InvalidateProductCachesAsync(productId, bumpCategories: false, ct);

        logger.LogInformation(
            "Adjusted stock for SKU {Sku} ({VariantId}): {OldStock} -> {NewStock} by user {UserId}",
            variant.Sku, variant.Id, oldStock, nextStock, currentUser.UserId);

        return new ProductVariantDto(
            variant.Id,
            variant.Sku,
            variant.Size,
            variant.Color,
            variant.ColorHex,
            variant.Price,
            variant.StockQuantity,
            JsonHelper.ParseAttributes(variant.AttributesJson),
            variant.IsActive,
            variant.RowVersion,
            variant.UpdatedAt);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
            throw new NotFoundException("Product", id);

        product.IsDeleted = true;
        product.Status = ProductStatus.Archived;
        product.UpdatedById = currentUser.UserId;
        product.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);
        await InvalidateProductCachesAsync(id, bumpCategories: true, ct);

        logger.LogInformation("Soft-deleted product {ProductId} by user {UserId}", id, currentUser.UserId);
    }

    public async Task<IReadOnlyList<ProductImageDto>> UploadImagesAsync(Guid productId, IReadOnlyList<ImageUploadInput> files, CancellationToken ct = default)
    {
        if (files.Count == 0)
            throw new BusinessRuleException("Please provide at least one image file.");

        var product = await db.Products
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == productId, ct);

        if (product is null)
            throw new NotFoundException("Product", productId);

        if (product.Images.Count + files.Count > MaxImagesPerProduct)
            throw new BusinessRuleException($"A product can have at most {MaxImagesPerProduct} images.");

        var createdImages = new List<ProductImage>();
        var savedUrls = new List<string>();
        var hasPrimary = product.Images.Any(i => i.IsPrimary);
        var nextSortOrder = product.Images.Count == 0 ? 0 : product.Images.Max(i => i.SortOrder) + 1;

        try
        {
            foreach (var file in files)
            {
                if (file.Length <= 0)
                    throw new BusinessRuleException($"File '{file.FileName}' is empty.");

                if (file.Length > DefaultMaxImageBytes)
                    throw new PayloadTooLargeException($"File '{file.FileName}' exceeds the maximum allowed size of 5 MB.");

                using var buffer = new MemoryStream();
                await file.Content.CopyToAsync(buffer, ct);
                var bytes = buffer.ToArray();

                var (detectedExt, detectedMime) = ValidateImageSignature(bytes, file.FileName);
                buffer.Position = 0;

                var stored = await fileStorage.SaveProductImageAsync(productId, buffer, detectedExt, ct);
                savedUrls.Add(stored.RelativeUrl);

                var image = new ProductImage
                {
                    Id = Guid.NewGuid(),
                    ProductId = productId,
                    Url = stored.RelativeUrl,
                    FileName = Path.GetFileName(file.FileName),
                    ContentType = detectedMime,
                    SizeBytes = stored.SizeBytes,
                    AltText = string.IsNullOrWhiteSpace(file.AltText) ? product.Name : file.AltText.Trim(),
                    SortOrder = nextSortOrder++,
                    IsPrimary = !hasPrimary,
                    CreatedAt = DateTimeOffset.UtcNow
                };

                hasPrimary = true;
                createdImages.Add(image);
            }

            db.ProductImages.AddRange(createdImages);
            product.UpdatedAt = DateTimeOffset.UtcNow;
            product.UpdatedById = currentUser.UserId;
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var url in savedUrls)
            {
                await fileStorage.DeleteAsync(url, CancellationToken.None);
            }
            throw;
        }

        await InvalidateProductCachesAsync(productId, bumpCategories: false, ct);
        logger.LogInformation("Uploaded {Count} image(s) for product {ProductId}", createdImages.Count, productId);

        return createdImages
            .Select(i => new ProductImageDto(i.Id, i.Url, i.FileName, i.ContentType, i.SizeBytes, i.AltText, i.SortOrder, i.IsPrimary, i.CreatedAt))
            .ToList();
    }

    public async Task<ProductImageDto> SetPrimaryImageAsync(Guid productId, Guid imageId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var images = await db.ProductImages
            .Where(i => i.ProductId == productId)
            .ToListAsync(ct);

        var target = images.FirstOrDefault(i => i.Id == imageId);
        if (target is null)
            throw new NotFoundException("ProductImage", imageId);

        // Clear existing primary first to satisfy partial unique index (product_id WHERE is_primary = true)
        foreach (var img in images.Where(i => i.IsPrimary && i.Id != imageId))
            img.IsPrimary = false;

        await db.SaveChangesAsync(ct);

        target.IsPrimary = true;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await InvalidateProductCachesAsync(productId, bumpCategories: false, ct);

        return new ProductImageDto(target.Id, target.Url, target.FileName, target.ContentType, target.SizeBytes, target.AltText, target.SortOrder, target.IsPrimary, target.CreatedAt);
    }

    public async Task DeleteImageAsync(Guid productId, Guid imageId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var images = await db.ProductImages
            .Where(i => i.ProductId == productId)
            .OrderBy(i => i.SortOrder)
            .ToListAsync(ct);

        var target = images.FirstOrDefault(i => i.Id == imageId);
        if (target is null)
            throw new NotFoundException("ProductImage", imageId);

        var wasPrimary = target.IsPrimary;
        var relativeUrl = target.Url;

        db.ProductImages.Remove(target);
        await db.SaveChangesAsync(ct);

        if (wasPrimary)
        {
            var replacement = images.FirstOrDefault(i => i.Id != imageId);
            if (replacement is not null)
            {
                replacement.IsPrimary = true;
                await db.SaveChangesAsync(ct);
            }
        }

        await tx.CommitAsync(ct);
        await fileStorage.DeleteAsync(relativeUrl, ct);
        await InvalidateProductCachesAsync(productId, bumpCategories: false, ct);

        logger.LogInformation("Deleted image {ImageId} from product {ProductId}", imageId, productId);
    }

    private async Task<ProductDetailDto?> LoadDetailDtoAsync(Guid id, CancellationToken ct)
    {
        var row = await db.Products
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new
            {
                p.Id,
                p.Name,
                p.Slug,
                p.Brand,
                p.Description,
                p.BasePrice,
                p.Currency,
                Status = p.Status.ToString(),
                p.CategoryId,
                CategoryName = p.Category.Name,
                CategorySchemaJson = p.Category.AttributeSchemaJson,
                p.AttributesJson,
                p.RowVersion,
                CreatedByEmail = p.CreatedBy != null ? p.CreatedBy.Email : null,
                UpdatedByEmail = p.UpdatedBy != null ? p.UpdatedBy.Email : null,
                p.CreatedAt,
                p.UpdatedAt,
                Variants = p.Variants
                    .OrderBy(v => v.Size)
                    .ThenBy(v => v.Color)
                    .Select(v => new
                    {
                        v.Id,
                        v.Sku,
                        v.Size,
                        v.Color,
                        v.ColorHex,
                        v.Price,
                        v.StockQuantity,
                        v.AttributesJson,
                        v.IsActive,
                        v.RowVersion,
                        v.UpdatedAt
                    })
                    .ToList(),
                Images = p.Images
                    .OrderByDescending(i => i.IsPrimary)
                    .ThenBy(i => i.SortOrder)
                    .Select(i => new ProductImageDto(
                        i.Id, i.Url, i.FileName, i.ContentType, i.SizeBytes, i.AltText, i.SortOrder, i.IsPrimary, i.CreatedAt))
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (row is null)
            return null;

        return new ProductDetailDto(
            row.Id,
            row.Name,
            row.Slug,
            row.Brand,
            row.Description,
            row.BasePrice,
            row.Currency,
            row.Status,
            row.CategoryId,
            row.CategoryName,
            JsonHelper.ParseStringList(row.CategorySchemaJson),
            JsonHelper.ParseAttributes(row.AttributesJson),
            row.Variants.Select(v => new ProductVariantDto(
                v.Id,
                v.Sku,
                v.Size,
                v.Color,
                v.ColorHex,
                v.Price,
                v.StockQuantity,
                JsonHelper.ParseAttributes(v.AttributesJson),
                v.IsActive,
                v.RowVersion,
                v.UpdatedAt)).ToList(),
            row.Images,
            row.RowVersion,
            row.CreatedByEmail,
            row.UpdatedByEmail,
            row.CreatedAt,
            row.UpdatedAt);
    }

    private async Task<string> EnsureUniqueSlugAsync(string baseSlug, Guid? excludeProductId, CancellationToken ct)
    {
        var candidate = baseSlug;
        var suffix = 2;

        while (await db.Products.AsNoTracking().AnyAsync(
                   p => p.Slug == candidate && (!excludeProductId.HasValue || p.Id != excludeProductId.Value), ct))
        {
            candidate = $"{baseSlug}-{suffix++}";
        }

        return candidate;
    }

    private async Task InvalidateProductCachesAsync(Guid productId, bool bumpCategories, CancellationToken ct)
    {
        await cache.RemoveAsync(DetailCacheKey(productId), ct);
        await cache.BumpVersionAsync(ProductCacheNamespace, ct);
        if (bumpCategories)
            await cache.BumpVersionAsync(CategoryCacheNamespace, ct);
    }

    private static string DetailCacheKey(Guid id) => $"{ProductCacheNamespace}:detail:{id:N}";

    private static string ComputeHash(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes)[..16].ToLowerInvariant();
    }

    private static (string Extension, string MimeType) ValidateImageSignature(byte[] bytes, string fileName)
    {
        // JPEG: FF D8 FF
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return (".jpg", "image/jpeg");

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (bytes.Length >= 8 &&
            bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
            bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
            return (".png", "image/png");

        // WebP: RIFF....WEBP
        if (bytes.Length >= 12 &&
            bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
            bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50)
            return (".webp", "image/webp");

        throw new UnsupportedMediaTypeException(
            $"File '{fileName}' is not a valid JPEG, PNG, or WebP image (signature verification failed).");
    }
}
