using FashionShop.Application.DTOs;
using FashionShop.Application.Validators;
using FashionShop.Domain.Enums;
using FluentAssertions;

namespace FashionShop.Tests;

public sealed class ProductValidatorsUnitTests
{
    private readonly CreateProductRequestValidator _createValidator = new();
    private readonly AdjustStockRequestValidator _stockValidator = new();
    private readonly ProductQueryParamsValidator _queryValidator = new();

    [Fact]
    public void CreateProduct_ShouldFail_WhenDuplicateSkusExistInRequest()
    {
        var request = new CreateProductRequest(
            Name: "Silk Blouse",
            Brand: "Atelier",
            CategoryId: Guid.NewGuid(),
            Description: "100% Mulberry silk",
            BasePrice: 120m,
            Currency: "USD",
            Status: ProductStatus.Active,
            Attributes: new Dictionary<string, string> { ["material"] = "Silk" },
            Variants:
            [
                new ProductVariantInputDto(null, "AT-SILK-M", "M", "Ivory", "#FFFFF0", 120m, 10, null),
                new ProductVariantInputDto(null, "at-silk-m", "L", "Black", "#000000", 120m, 5, null)
            ]);

        var result = _createValidator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("Duplicate SKU"));
    }

    [Fact]
    public void CreateProduct_ShouldFail_WhenNegativePriceOrStockOrInvalidColorHex()
    {
        var request = new CreateProductRequest(
            Name: "Denim Jacket",
            Brand: "Atelier",
            CategoryId: Guid.NewGuid(),
            Description: null,
            BasePrice: -10m,
            Currency: "US",
            Status: ProductStatus.Draft,
            Attributes: null,
            Variants:
            [
                new ProductVariantInputDto(null, "AT-DNM-M", "M", "Indigo", "not-a-hex", -5m, -1, null)
            ]);

        var result = _createValidator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "BasePrice");
        result.Errors.Should().Contain(e => e.PropertyName == "Currency");
        result.Errors.Should().Contain(e => e.PropertyName.Contains("ColorHex"));
        result.Errors.Should().Contain(e => e.PropertyName.Contains("StockQuantity"));
    }

    [Fact]
    public void AdjustStock_ShouldFail_WhenBothDeltaAndSetQuantityProvided()
    {
        var result = _stockValidator.Validate(new AdjustStockRequest(Delta: 5, SetQuantity: 10, RowVersion: null));
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void QueryParams_ShouldFail_WhenMinPriceExceedsMaxPriceOrPageSizeExceeds100()
    {
        var result = _queryValidator.Validate(new ProductQueryParams(MinPrice: 200m, MaxPrice: 100m, PageSize: 250));
        result.IsValid.Should().BeFalse();
    }
}
