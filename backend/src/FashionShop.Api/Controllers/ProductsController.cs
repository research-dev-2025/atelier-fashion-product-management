using FashionShop.Application.Common;
using FashionShop.Application.DTOs;
using FashionShop.Application.Services;
using FashionShop.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FashionShop.Api.Controllers;

[ApiController]
[Route("api/v1/products")]
public sealed class ProductsController(IProductService productService) : ControllerBase
{
    private const string AdminOrStaff = $"{RoleNames.Admin},{RoleNames.Staff}";

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PagedResult<ProductSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ProductSummaryDto>>> GetProducts(
        [FromQuery] ProductQueryParams query,
        CancellationToken ct)
    {
        var result = await productService.GetProductsAsync(query, ct);
        return Ok(result);
    }

    [HttpGet("stats")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ProductStatsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProductStatsDto>> GetStats(CancellationToken ct)
    {
        var stats = await productService.GetStatsAsync(ct);
        return Ok(stats);
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ProductDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDetailDto>> GetById(Guid id, CancellationToken ct)
    {
        var product = await productService.GetByIdAsync(id, ct);
        Response.Headers.ETag = FormatETag(product.RowVersion);
        return Ok(product);
    }

    [HttpPost]
    [Authorize(Roles = AdminOrStaff)]
    [EnableRateLimiting("write")]
    [ProducesResponseType(typeof(ProductDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProductDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductDetailDto>> Create(
        [FromBody] CreateProductRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var result = await productService.CreateAsync(request, idempotencyKey, ct);
        Response.Headers.ETag = FormatETag(result.Product.RowVersion);

        if (result.IsIdempotentReplay)
        {
            Response.Headers["X-Idempotent-Replay"] = "true";
            return Ok(result.Product);
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Product.Id }, result.Product);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AdminOrStaff)]
    [EnableRateLimiting("write")]
    [ProducesResponseType(typeof(ProductDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductDetailDto>> Update(
        Guid id,
        [FromBody] UpdateProductRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken ct)
    {
        var ifMatchVersion = ParseETagVersion(ifMatch);
        var updated = await productService.UpdateAsync(id, request, ifMatchVersion, ct);
        Response.Headers.ETag = FormatETag(updated.RowVersion);
        return Ok(updated);
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = AdminOrStaff)]
    [EnableRateLimiting("write")]
    [ProducesResponseType(typeof(ProductDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductDetailDto>> UpdateStatus(
        Guid id,
        [FromBody] UpdateProductStatusRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken ct)
    {
        var ifMatchVersion = ParseETagVersion(ifMatch);
        var updated = await productService.UpdateStatusAsync(id, request, ifMatchVersion, ct);
        Response.Headers.ETag = FormatETag(updated.RowVersion);
        return Ok(updated);
    }

    [HttpPatch("{id:guid}/variants/{variantId:guid}/stock")]
    [Authorize(Roles = AdminOrStaff)]
    [EnableRateLimiting("write")]
    [ProducesResponseType(typeof(ProductVariantDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductVariantDto>> AdjustStock(
        Guid id,
        Guid variantId,
        [FromBody] AdjustStockRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken ct)
    {
        var ifMatchVersion = ParseETagVersion(ifMatch);
        var updated = await productService.AdjustStockAsync(id, variantId, request, ifMatchVersion, ct);
        Response.Headers.ETag = FormatETag(updated.RowVersion);
        return Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    [EnableRateLimiting("write")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await productService.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/images")]
    [Authorize(Roles = AdminOrStaff)]
    [EnableRateLimiting("write")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    [ProducesResponseType(typeof(IReadOnlyList<ProductImageDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<IReadOnlyList<ProductImageDto>>> UploadImages(
        Guid id,
        [FromForm] List<IFormFile> files,
        CancellationToken ct)
    {
        var inputs = new List<ImageUploadInput>(files.Count);
        var openedStreams = new List<Stream>(files.Count);
        try
        {
            foreach (var file in files)
            {
                var stream = file.OpenReadStream();
                openedStreams.Add(stream);
                inputs.Add(new ImageUploadInput(stream, file.FileName, file.ContentType, file.Length));
            }

            var uploaded = await productService.UploadImagesAsync(id, inputs, ct);
            return StatusCode(StatusCodes.Status201Created, uploaded);
        }
        finally
        {
            foreach (var s in openedStreams)
                await s.DisposeAsync();
        }
    }

    [HttpPatch("{id:guid}/images/{imageId:guid}/primary")]
    [Authorize(Roles = AdminOrStaff)]
    [EnableRateLimiting("write")]
    [ProducesResponseType(typeof(ProductImageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductImageDto>> SetPrimaryImage(Guid id, Guid imageId, CancellationToken ct)
    {
        var updated = await productService.SetPrimaryImageAsync(id, imageId, ct);
        return Ok(updated);
    }

    [HttpDelete("{id:guid}/images/{imageId:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    [EnableRateLimiting("write")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteImage(Guid id, Guid imageId, CancellationToken ct)
    {
        await productService.DeleteImageAsync(id, imageId, ct);
        return NoContent();
    }

    private static string FormatETag(uint version) => $"W/\"v{version}\"";

    private static uint? ParseETagVersion(string? ifMatch)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
            return null;

        var cleaned = ifMatch.Trim()
            .Replace("W/", "", StringComparison.OrdinalIgnoreCase)
            .Trim('"')
            .TrimStart('v', 'V');

        return uint.TryParse(cleaned, out var version) ? version : null;
    }
}
