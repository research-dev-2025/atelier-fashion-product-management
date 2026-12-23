using FashionShop.Application.Common;
using FashionShop.Application.DTOs;
using FashionShop.Application.Interfaces;
using FashionShop.Domain.Entities;
using FashionShop.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FashionShop.Application.Services;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken ct = default);
    Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken ct = default);
}

public sealed class CategoryService(
    IApplicationDbContext db,
    ICacheService cache,
    IValidator<CreateCategoryRequest> createValidator,
    ILogger<CategoryService> logger) : ICategoryService
{
    private const string CacheNamespace = "categories";

    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken ct = default)
    {
        var version = await cache.GetVersionAsync(CacheNamespace, ct);
        var cacheKey = $"{CacheNamespace}:v{version}:all";

        var cached = await cache.GetAsync<List<CategoryDto>>(cacheKey, ct);
        if (cached is not null)
            return cached;

        var rows = await db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Slug,
                c.Description,
                c.ParentCategoryId,
                ParentCategoryName = c.ParentCategory != null ? c.ParentCategory.Name : null,
                c.AttributeSchemaJson,
                ProductCount = c.Products.Count(),
                c.CreatedAt,
                c.UpdatedAt
            })
            .ToListAsync(ct);

        var result = rows
            .Select(c => new CategoryDto(
                c.Id,
                c.Name,
                c.Slug,
                c.Description,
                c.ParentCategoryId,
                c.ParentCategoryName,
                JsonHelper.ParseStringList(c.AttributeSchemaJson),
                c.ProductCount,
                c.CreatedAt,
                c.UpdatedAt))
            .ToList();

        await cache.SetAsync(cacheKey, result, TimeSpan.FromMinutes(10), ct);
        return result;
    }

    public async Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken ct = default)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);

        Category? parent = null;
        if (request.ParentCategoryId.HasValue)
        {
            parent = await db.Categories
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.ParentCategoryId.Value, ct);
            if (parent is null)
                throw new NotFoundException("ParentCategory", request.ParentCategoryId.Value);
        }

        var baseSlug = SlugGenerator.Generate(request.Name);
        var slugExists = await db.Categories.AsNoTracking().AnyAsync(c => c.Slug == baseSlug, ct);
        if (slugExists)
            throw new ConflictException($"A category with slug '{baseSlug}' already exists.", "duplicate_category_slug");

        var now = DateTimeOffset.UtcNow;
        var entity = new Category
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Slug = baseSlug,
            Description = request.Description?.Trim(),
            ParentCategoryId = request.ParentCategoryId,
            AttributeSchemaJson = JsonHelper.SerializeStringList(request.AttributeSchema),
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Categories.Add(entity);
        await db.SaveChangesAsync(ct);

        await cache.BumpVersionAsync(CacheNamespace, ct);
        logger.LogInformation("Created category {CategoryId} ({CategorySlug})", entity.Id, entity.Slug);

        return new CategoryDto(
            entity.Id,
            entity.Name,
            entity.Slug,
            entity.Description,
            entity.ParentCategoryId,
            parent?.Name,
            JsonHelper.ParseStringList(entity.AttributeSchemaJson),
            0,
            entity.CreatedAt,
            entity.UpdatedAt);
    }
}
