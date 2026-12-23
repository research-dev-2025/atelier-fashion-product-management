using FashionShop.Application.DTOs;
using FluentValidation;

namespace FashionShop.Application.Validators;

public sealed class ProductVariantInputValidator : AbstractValidator<ProductVariantInputDto>
{
    public ProductVariantInputValidator()
    {
        RuleFor(x => x.Sku)
            .NotEmpty().WithMessage("SKU is required.")
            .MaximumLength(64)
            .Matches("^[A-Za-z0-9._-]+$").WithMessage("SKU may only contain letters, numbers, dots, underscores, and hyphens.");

        RuleFor(x => x.Size)
            .NotEmpty().WithMessage("Size is required.")
            .MaximumLength(30);

        RuleFor(x => x.Color)
            .NotEmpty().WithMessage("Color is required.")
            .MaximumLength(50);

        RuleFor(x => x.ColorHex)
            .Matches("^#[0-9A-Fa-f]{6}$").WithMessage("ColorHex must be a valid hex code like #111827.")
            .When(x => !string.IsNullOrWhiteSpace(x.ColorHex));

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0).WithMessage("Variant price must be non-negative.")
            .LessThanOrEqualTo(1_000_000_000m);

        RuleFor(x => x.StockQuantity)
            .GreaterThanOrEqualTo(0).WithMessage("Stock quantity cannot be negative.")
            .LessThanOrEqualTo(10_000_000);

        RuleFor(x => x.Attributes)
            .Must(attrs => attrs is null || attrs.Count <= 20)
            .WithMessage("Variant attributes cannot exceed 20 keys.");
    }
}

public sealed class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Product name is required.")
            .MaximumLength(200);

        RuleFor(x => x.Brand)
            .NotEmpty().WithMessage("Brand is required.")
            .MaximumLength(100);

        RuleFor(x => x.CategoryId)
            .NotEmpty().WithMessage("Category is required.");

        RuleFor(x => x.Description)
            .MaximumLength(4000)
            .When(x => x.Description is not null);

        RuleFor(x => x.BasePrice)
            .GreaterThanOrEqualTo(0).WithMessage("Base price must be non-negative.")
            .LessThanOrEqualTo(1_000_000_000m);

        RuleFor(x => x.Currency)
            .NotEmpty()
            .Length(3).WithMessage("Currency must be a 3-letter ISO code (e.g., USD, VND).")
            .Matches("^[A-Za-z]{3}$").WithMessage("Currency must contain 3 letters.");

        RuleFor(x => x.Status).IsInEnum();

        RuleFor(x => x.Attributes)
            .Must(attrs => attrs is null || attrs.Count <= 30)
            .WithMessage("Product attributes cannot exceed 30 keys.")
            .Must(attrs => attrs is null || attrs.All(kv => kv.Key.Trim().Length is > 0 and <= 64 && (kv.Value?.Length ?? 0) <= 500))
            .WithMessage("Each attribute key must be 1–64 chars and value at most 500 chars.");

        RuleFor(x => x.Variants)
            .NotEmpty().WithMessage("At least one product variant is required.")
            .Must(variants => variants.Count <= 100).WithMessage("A product can have at most 100 variants.")
            .Must(HaveUniqueSkus).WithMessage("Duplicate SKU found within the submitted variants.");

        RuleForEach(x => x.Variants).SetValidator(new ProductVariantInputValidator());
    }

    private static bool HaveUniqueSkus(IReadOnlyList<ProductVariantInputDto>? variants)
    {
        if (variants is null) return true;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return variants.All(v => !string.IsNullOrWhiteSpace(v.Sku) && seen.Add(v.Sku.Trim()));
    }
}

public sealed class UpdateProductRequestValidator : AbstractValidator<UpdateProductRequest>
{
    public UpdateProductRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Product name is required.")
            .MaximumLength(200);

        RuleFor(x => x.Brand)
            .NotEmpty().WithMessage("Brand is required.")
            .MaximumLength(100);

        RuleFor(x => x.CategoryId)
            .NotEmpty().WithMessage("Category is required.");

        RuleFor(x => x.Description)
            .MaximumLength(4000)
            .When(x => x.Description is not null);

        RuleFor(x => x.BasePrice)
            .GreaterThanOrEqualTo(0).WithMessage("Base price must be non-negative.")
            .LessThanOrEqualTo(1_000_000_000m);

        RuleFor(x => x.Currency)
            .NotEmpty()
            .Length(3)
            .Matches("^[A-Za-z]{3}$");

        RuleFor(x => x.Status).IsInEnum();

        RuleFor(x => x.Attributes)
            .Must(attrs => attrs is null || attrs.Count <= 30)
            .WithMessage("Product attributes cannot exceed 30 keys.")
            .Must(attrs => attrs is null || attrs.All(kv => kv.Key.Trim().Length is > 0 and <= 64 && (kv.Value?.Length ?? 0) <= 500))
            .WithMessage("Each attribute key must be 1–64 chars and value at most 500 chars.");

        RuleFor(x => x.Variants)
            .NotEmpty().WithMessage("At least one product variant is required.")
            .Must(variants => variants.Count <= 100)
            .Must(HaveUniqueSkus).WithMessage("Duplicate SKU found within the submitted variants.");

        RuleForEach(x => x.Variants).SetValidator(new ProductVariantInputValidator());
    }

    private static bool HaveUniqueSkus(IReadOnlyList<ProductVariantInputDto>? variants)
    {
        if (variants is null) return true;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return variants.All(v => !string.IsNullOrWhiteSpace(v.Sku) && seen.Add(v.Sku.Trim()));
    }
}

public sealed class UpdateProductStatusRequestValidator : AbstractValidator<UpdateProductStatusRequest>
{
    public UpdateProductStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
    }
}

public sealed class AdjustStockRequestValidator : AbstractValidator<AdjustStockRequest>
{
    public AdjustStockRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => (x.Delta.HasValue && !x.SetQuantity.HasValue) || (!x.Delta.HasValue && x.SetQuantity.HasValue))
            .WithMessage("Provide either 'delta' or 'setQuantity', but not both.");

        RuleFor(x => x.SetQuantity)
            .GreaterThanOrEqualTo(0).WithMessage("Stock quantity cannot be negative.")
            .LessThanOrEqualTo(10_000_000)
            .When(x => x.SetQuantity.HasValue);

        RuleFor(x => x.Delta)
            .InclusiveBetween(-1_000_000, 1_000_000)
            .When(x => x.Delta.HasValue);
    }
}

public sealed class ProductQueryParamsValidator : AbstractValidator<ProductQueryParams>
{
    private static readonly HashSet<string> AllowedSorts = new(StringComparer.OrdinalIgnoreCase)
    {
        "newest", "price_asc", "price_desc", "name_asc"
    };

    public ProductQueryParamsValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.MinPrice).GreaterThanOrEqualTo(0).When(x => x.MinPrice.HasValue);
        RuleFor(x => x.MaxPrice).GreaterThanOrEqualTo(0).When(x => x.MaxPrice.HasValue);
        RuleFor(x => x)
            .Must(x => !x.MinPrice.HasValue || !x.MaxPrice.HasValue || x.MinPrice <= x.MaxPrice)
            .WithMessage("minPrice cannot be greater than maxPrice.");
        RuleFor(x => x.SortBy)
            .Must(s => string.IsNullOrWhiteSpace(s) || AllowedSorts.Contains(s))
            .WithMessage("sortBy must be one of: newest, price_asc, price_desc, name_asc.");
    }
}
