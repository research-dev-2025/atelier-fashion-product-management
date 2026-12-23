namespace FashionShop.Application.DTOs;

public sealed record CategoryDto(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    Guid? ParentCategoryId,
    string? ParentCategoryName,
    IReadOnlyList<string> AttributeSchema,
    int ProductCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateCategoryRequest(
    string Name,
    string? Description,
    Guid? ParentCategoryId,
    IReadOnlyList<string>? AttributeSchema);
