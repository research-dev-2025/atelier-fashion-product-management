using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FashionShop.Application.Common;
using FashionShop.Application.DTOs;
using FashionShop.Domain.Enums;
using FluentAssertions;

namespace FashionShop.Tests;

public sealed class ProductApiIntegrationTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string email, string password)
    {
        var client = factory.CreateClient();
        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var auth = await loginResp.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        auth.Should().NotBeNull();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private async Task<Guid> GetFirstCategoryIdAsync(HttpClient client)
    {
        var categories = await client.GetFromJsonAsync<List<CategoryDto>>("/api/v1/categories", JsonOptions);
        categories.Should().NotBeNullOrEmpty();
        return categories![0].Id;
    }

    [Fact]
    public async Task PublicEndpoints_ShouldAllowAnonymousReads_AndBlockAnonymousWrites()
    {
        var client = factory.CreateClient();

        var listResp = await client.GetAsync("/api/v1/products");
        listResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var paged = await listResp.Content.ReadFromJsonAsync<PagedResult<ProductSummaryDto>>(JsonOptions);
        paged!.Items.Should().NotBeEmpty();

        var categoryId = await GetFirstCategoryIdAsync(client);
        var writeResp = await client.PostAsJsonAsync("/api/v1/products", new CreateProductRequest(
            "Unauthorized Item", "Brand", categoryId, null, 50m, "USD", ProductStatus.Draft, null,
            [new ProductVariantInputDto(null, "UNAUTH-01", "M", "Black", "#000000", 50m, 5, null)]));

        writeResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Rbac_ShouldBlockViewerWrites_AndBlockStaffDeletes()
    {
        var viewerClient = await CreateAuthenticatedClientAsync("viewer@atelier.vn", "ChangeMeViewer!2026");
        var categoryId = await GetFirstCategoryIdAsync(viewerClient);

        var viewerCreate = await viewerClient.PostAsJsonAsync("/api/v1/products", new CreateProductRequest(
            "Viewer Blocked", "Brand", categoryId, null, 50m, "USD", ProductStatus.Draft, null,
            [new ProductVariantInputDto(null, "VIEW-01", "M", "Black", "#000000", 50m, 5, null)]));
        viewerCreate.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var staffClient = await CreateAuthenticatedClientAsync("staff@atelier.vn", "ChangeMeStaff!2026");
        var staffCreate = await staffClient.PostAsJsonAsync("/api/v1/products", new CreateProductRequest(
            "Staff Created Shirt", "Atelier", categoryId, "Nice shirt", 65m, "USD", ProductStatus.Active,
            new Dictionary<string, string> { ["material"] = "Cotton" },
            [new ProductVariantInputDto(null, "STAFF-SKU-01", "M", "Navy", "#1E3A5F", 65m, 10, null)]));
        staffCreate.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await staffCreate.Content.ReadFromJsonAsync<ProductDetailDto>(JsonOptions);

        // Staff cannot delete products (Admin only)
        var staffDelete = await staffClient.DeleteAsync($"/api/v1/products/{created!.Id}");
        staffDelete.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Admin can delete it
        var adminClient = await CreateAuthenticatedClientAsync("admin@atelier.vn", "ChangeMeAdmin!2026");
        var adminDelete = await adminClient.DeleteAsync($"/api/v1/products/{created.Id}");
        adminDelete.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Soft-deleted product returns 404
        var getDeleted = await adminClient.GetAsync($"/api/v1/products/{created.Id}");
        getDeleted.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task IdempotencyKey_ShouldReplaySameResponse_AndRejectMismatchedPayload()
    {
        var adminClient = await CreateAuthenticatedClientAsync("admin@atelier.vn", "ChangeMeAdmin!2026");
        var categoryId = await GetFirstCategoryIdAsync(adminClient);
        var key = $"test-key-{Guid.NewGuid():N}";

        var payload = new CreateProductRequest(
            "Idempotent Cashmere Knit", "Atelier", categoryId, "Soft cashmere", 210m, "USD", ProductStatus.Active,
            new Dictionary<string, string> { ["material"] = "100% Cashmere" },
            [new ProductVariantInputDto(null, $"IDEMP-{Guid.NewGuid():N}"[..16], "M", "Cream", "#F5F5DC", 210m, 8, null)]);

        using var req1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/products") { Content = JsonContent.Create(payload) };
        req1.Headers.Add("Idempotency-Key", key);
        var resp1 = await adminClient.SendAsync(req1);
        resp1.StatusCode.Should().Be(HttpStatusCode.Created);
        var prod1 = await resp1.Content.ReadFromJsonAsync<ProductDetailDto>(JsonOptions);

        // Replay with exact same key & payload
        using var req2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/products") { Content = JsonContent.Create(payload) };
        req2.Headers.Add("Idempotency-Key", key);
        var resp2 = await adminClient.SendAsync(req2);
        resp2.StatusCode.Should().Be(HttpStatusCode.OK);
        resp2.Headers.GetValues("X-Idempotent-Replay").Should().Contain("true");
        var prod2 = await resp2.Content.ReadFromJsonAsync<ProductDetailDto>(JsonOptions);
        prod2!.Id.Should().Be(prod1!.Id);

        // Reuse same key with DIFFERENT payload -> 409 Conflict
        var differentPayload = payload with { Name = "Different Product Name" };
        using var req3 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/products") { Content = JsonContent.Create(differentPayload) };
        req3.Headers.Add("Idempotency-Key", key);
        var resp3 = await adminClient.SendAsync(req3);
        resp3.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task OptimisticConcurrency_ShouldReturn409Conflict_WhenRowVersionIsStale()
    {
        var adminClient = await CreateAuthenticatedClientAsync("admin@atelier.vn", "ChangeMeAdmin!2026");
        var categoryId = await GetFirstCategoryIdAsync(adminClient);
        var sku = $"OCC-{Guid.NewGuid():N}"[..14];

        var createResp = await adminClient.PostAsJsonAsync("/api/v1/products", new CreateProductRequest(
            "Tailored Pleated Trousers", "Atelier", categoryId, null, 130m, "USD", ProductStatus.Active,
            new Dictionary<string, string> { ["material"] = "Wool Blend" },
            [new ProductVariantInputDto(null, sku, "M", "Charcoal", "#333333", 130m, 15, null)]));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResp.Content.ReadFromJsonAsync<ProductDetailDto>(JsonOptions);
        var staleVersion = created!.RowVersion;

        // First update succeeds and increments RowVersion
        var update1 = new UpdateProductRequest(
            "Tailored Pleated Trousers v2", "Atelier", categoryId, "Updated", 135m, "USD", ProductStatus.Active,
            created.Attributes,
            [new ProductVariantInputDto(created.Variants[0].Id, sku, "M", "Charcoal", "#333333", 135m, 15, null)],
            staleVersion);
        var resp1 = await adminClient.PutAsJsonAsync($"/api/v1/products/{created.Id}", update1);
        resp1.StatusCode.Should().Be(HttpStatusCode.OK);

        // Second update using stale RowVersion -> 409 Conflict
        var update2 = update1 with { Name = "Conflicting Overwrite" };
        var resp2 = await adminClient.PutAsJsonAsync($"/api/v1/products/{created.Id}", update2);
        resp2.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task AdjustStock_ShouldPreventNegativeInventory_AndApplyValidDelta()
    {
        var adminClient = await CreateAuthenticatedClientAsync("admin@atelier.vn", "ChangeMeAdmin!2026");
        var categoryId = await GetFirstCategoryIdAsync(adminClient);
        var sku = $"STK-{Guid.NewGuid():N}"[..14];

        var createResp = await adminClient.PostAsJsonAsync("/api/v1/products", new CreateProductRequest(
            "Merino Cardigan", "Atelier", categoryId, null, 110m, "USD", ProductStatus.Active, null,
            [new ProductVariantInputDto(null, sku, "L", "Forest", "#22543D", 110m, 5, null)]));
        var created = await createResp.Content.ReadFromJsonAsync<ProductDetailDto>(JsonOptions);
        var variantId = created!.Variants[0].Id;

        // Deducting more than available stock -> 400 Bad Request
        var badStock = await adminClient.PatchAsJsonAsync(
            $"/api/v1/products/{created.Id}/variants/{variantId}/stock",
            new AdjustStockRequest(Delta: -10, SetQuantity: null, RowVersion: null));
        badStock.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Valid deduction
        var goodStock = await adminClient.PatchAsJsonAsync(
            $"/api/v1/products/{created.Id}/variants/{variantId}/stock",
            new AdjustStockRequest(Delta: -3, SetQuantity: null, RowVersion: null));
        goodStock.StatusCode.Should().Be(HttpStatusCode.OK);
        var updatedVariant = await goodStock.Content.ReadFromJsonAsync<ProductVariantDto>(JsonOptions);
        updatedVariant!.StockQuantity.Should().Be(2);
    }

    [Fact]
    public async Task UploadImages_ShouldAcceptValidPng_AndRejectSpoofedTextFile()
    {
        var adminClient = await CreateAuthenticatedClientAsync("admin@atelier.vn", "ChangeMeAdmin!2026");
        var list = await adminClient.GetFromJsonAsync<PagedResult<ProductSummaryDto>>("/api/v1/products", JsonOptions);
        var productId = list!.Items[0].Id;

        // 1. Spoofed file claiming to be .png -> 415 Unsupported Media Type
        using (var fakeForm = new MultipartFormDataContent())
        {
            var fakeBytes = new ByteArrayContent(Encoding.UTF8.GetBytes("not a real png file"));
            fakeBytes.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            fakeForm.Add(fakeBytes, "files", "malicious.png");

            var fakeResp = await adminClient.PostAsync($"/api/v1/products/{productId}/images", fakeForm);
            fakeResp.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
        }

        // 2. Valid 1x1 PNG magic bytes -> 201 Created
        var validPng = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        using (var validForm = new MultipartFormDataContent())
        {
            var pngContent = new ByteArrayContent(validPng);
            pngContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            validForm.Add(pngContent, "files", "valid-photo.png");

            var okResp = await adminClient.PostAsync($"/api/v1/products/{productId}/images", validForm);
            okResp.StatusCode.Should().Be(HttpStatusCode.Created);
            var uploaded = await okResp.Content.ReadFromJsonAsync<List<ProductImageDto>>(JsonOptions);
            uploaded.Should().HaveCount(1);
            uploaded![0].Url.Should().StartWith("/uploads/products/");
        }
    }

    [Fact]
    public async Task FilterByDynamicJsonAttribute_ShouldReturnMatchingProducts()
    {
        var client = factory.CreateClient();
        var resp = await client.GetAsync("/api/v1/products?attributeKey=material&attributeValue=Linen");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);

        var paged = await resp.Content.ReadFromJsonAsync<PagedResult<ProductSummaryDto>>(JsonOptions);
        paged!.Items.Should().Contain(p => p.Name.Contains("Linen"));
    }
}
