using FashionShop.Domain.Entities;
using FashionShop.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FashionShop.Infrastructure.Persistence;

public sealed class DatabaseSeeder(
    AppDbContext db,
    IPasswordHasher<User> passwordHasher,
    IConfiguration configuration,
    ILogger<DatabaseSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (bool.TryParse(configuration["Seed:Enabled"], out var enabled) && !enabled)
            return;

        await SeedRolesAndUsersAsync(ct);
        await SeedCatalogAsync(ct);
    }

    private async Task SeedRolesAndUsersAsync(CancellationToken ct)
    {
        if (!await db.Roles.AnyAsync(ct))
        {
            var now = DateTimeOffset.UtcNow;
            db.Roles.AddRange(
                new Role { Id = Guid.NewGuid(), Name = RoleNames.Admin, Description = "Full catalog, category, and deletion privileges.", CreatedAt = now },
                new Role { Id = Guid.NewGuid(), Name = RoleNames.Staff, Description = "Create/edit products, upload images, and adjust inventory.", CreatedAt = now },
                new Role { Id = Guid.NewGuid(), Name = RoleNames.Viewer, Description = "Read-only catalog access.", CreatedAt = now }
            );
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Seeded default RBAC roles (Admin, Staff, Viewer).");
        }

        if (!await db.Users.AnyAsync(ct))
        {
            var roles = await db.Roles.ToDictionaryAsync(r => r.Name, ct);
            var now = DateTimeOffset.UtcNow;

            var accounts = new[]
            {
                (
                    Email: (configuration["Seed:AdminEmail"] ?? "admin@atelier.vn").Trim().ToLowerInvariant(),
                    Password: configuration["Seed:AdminPassword"] ?? "ChangeMeAdmin!2026",
                    FullName: "Atelier Admin",
                    Role: RoleNames.Admin
                ),
                (
                    Email: (configuration["Seed:StaffEmail"] ?? "staff@atelier.vn").Trim().ToLowerInvariant(),
                    Password: configuration["Seed:StaffPassword"] ?? "ChangeMeStaff!2026",
                    FullName: "Inventory Staff",
                    Role: RoleNames.Staff
                ),
                (
                    Email: (configuration["Seed:ViewerEmail"] ?? "viewer@atelier.vn").Trim().ToLowerInvariant(),
                    Password: configuration["Seed:ViewerPassword"] ?? "ChangeMeViewer!2026",
                    FullName: "Catalog Viewer",
                    Role: RoleNames.Viewer
                )
            };

            foreach (var acc in accounts)
            {
                var user = new User
                {
                    Id = Guid.NewGuid(),
                    Email = acc.Email,
                    FullName = acc.FullName,
                    RoleId = roles[acc.Role].Id,
                    IsActive = true,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                user.PasswordHash = passwordHasher.HashPassword(user, acc.Password);
                db.Users.Add(user);
            }

            await db.SaveChangesAsync(ct);
            logger.LogInformation("Seeded initial RBAC user accounts.");
        }
    }

    private async Task SeedCatalogAsync(CancellationToken ct)
    {
        if (await db.Categories.AnyAsync(ct))
            return;

        var admin = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Role.Name == RoleNames.Admin, ct);
        var now = DateTimeOffset.UtcNow;

        var clothing = new Category
        {
            Id = Guid.NewGuid(),
            Name = "Clothing",
            Slug = "clothing",
            Description = "Core ready-to-wear apparel.",
            AttributeSchemaJson = """["material","fit","season","careInstructions"]""",
            CreatedAt = now,
            UpdatedAt = now
        };

        var shirts = new Category
        {
            Id = Guid.NewGuid(),
            Name = "Shirts & Tops",
            Slug = "shirts-tops",
            Description = "Tailored linen shirts, tees, and knit tops.",
            ParentCategoryId = clothing.Id,
            AttributeSchemaJson = """["material","fit","collar","season"]""",
            CreatedAt = now,
            UpdatedAt = now
        };

        var outerwear = new Category
        {
            Id = Guid.NewGuid(),
            Name = "Outerwear",
            Slug = "outerwear",
            Description = "Structured coats, trench coats, and jackets.",
            ParentCategoryId = clothing.Id,
            AttributeSchemaJson = """["material","lining","waterResistant","season"]""",
            CreatedAt = now,
            UpdatedAt = now
        };

        var footwear = new Category
        {
            Id = Guid.NewGuid(),
            Name = "Footwear",
            Slug = "footwear",
            Description = "Minimalist leather sneakers, loafers, and boots.",
            AttributeSchemaJson = """["material","soleType","heelHeight","closure"]""",
            CreatedAt = now,
            UpdatedAt = now
        };

        var bags = new Category
        {
            Id = Guid.NewGuid(),
            Name = "Bags & Accessories",
            Slug = "bags-accessories",
            Description = "Everyday leather totes and small leather goods.",
            AttributeSchemaJson = """["material","compartments","waterproof","strapType"]""",
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Categories.AddRange(clothing, shirts, outerwear, footwear, bags);
        await db.SaveChangesAsync(ct);

        var products = new List<Product>
        {
            new()
            {
                Id = Guid.NewGuid(),
                CategoryId = shirts.Id,
                Name = "Relaxed Linen Camp Shirt",
                Slug = "relaxed-linen-camp-shirt",
                Brand = "Atelier Studio",
                Description = "Breathable 100% European flax linen shirt tailored with a relaxed camp collar and mother-of-pearl buttons.",
                BasePrice = 89.00m,
                Currency = "USD",
                Status = ProductStatus.Active,
                AttributesJson = """{"material":"100% European Linen","fit":"Relaxed Fit","collar":"Camp Collar","season":"Spring / Summer"}""",
                CreatedById = admin?.Id,
                UpdatedById = admin?.Id,
                CreatedAt = now.AddDays(-5),
                UpdatedAt = now.AddHours(-2),
                Variants =
                [
                    new ProductVariant { Id = Guid.NewGuid(), Sku = "AT-SHIRT-OAT-S", Size = "S", Color = "Oatmeal", ColorHex = "#D9CBB3", Price = 89.00m, StockQuantity = 18, CreatedAt = now, UpdatedAt = now },
                    new ProductVariant { Id = Guid.NewGuid(), Sku = "AT-SHIRT-OAT-M", Size = "M", Color = "Oatmeal", ColorHex = "#D9CBB3", Price = 89.00m, StockQuantity = 24, CreatedAt = now, UpdatedAt = now },
                    new ProductVariant { Id = Guid.NewGuid(), Sku = "AT-SHIRT-BLK-L", Size = "L", Color = "Charcoal", ColorHex = "#2B2D30", Price = 92.00m, StockQuantity = 4, CreatedAt = now, UpdatedAt = now }
                ]
            },
            new()
            {
                Id = Guid.NewGuid(),
                CategoryId = outerwear.Id,
                Name = "Double-Breasted Wool Trench",
                Slug = "double-breasted-wool-trench",
                Brand = "Maison Nord",
                Description = "Structured storm-flap trench coat crafted from water-repellent wool twill with satin cupro lining.",
                BasePrice = 295.00m,
                Currency = "USD",
                Status = ProductStatus.Active,
                AttributesJson = """{"material":"80% Wool / 20% Recycled Poly","lining":"Cupro Satin","waterResistant":"Yes (DWR Finish)","season":"Autumn / Winter"}""",
                CreatedById = admin?.Id,
                UpdatedById = admin?.Id,
                CreatedAt = now.AddDays(-4),
                UpdatedAt = now.AddHours(-5),
                Variants =
                [
                    new ProductVariant { Id = Guid.NewGuid(), Sku = "MN-COAT-CML-M", Size = "M", Color = "Camel", ColorHex = "#B68F65", Price = 295.00m, StockQuantity = 9, CreatedAt = now, UpdatedAt = now },
                    new ProductVariant { Id = Guid.NewGuid(), Sku = "MN-COAT-OLV-L", Size = "L", Color = "Deep Olive", ColorHex = "#4A5546", Price = 295.00m, StockQuantity = 2, CreatedAt = now, UpdatedAt = now }
                ]
            },
            new()
            {
                Id = Guid.NewGuid(),
                CategoryId = footwear.Id,
                Name = "Minimalist Calfskin Court Sneaker",
                Slug = "minimalist-calfskin-court-sneaker",
                Brand = "Kuro Lab",
                Description = "Low-profile Italian calfskin sneaker with stitched Margom rubber cupsole and cushioned footbed.",
                BasePrice = 175.00m,
                Currency = "USD",
                Status = ProductStatus.Active,
                AttributesJson = """{"material":"Full-Grain Italian Calfskin","soleType":"Margom Rubber","heelHeight":"3.0 cm","closure":"Waxed Cotton Laces"}""",
                CreatedById = admin?.Id,
                UpdatedById = admin?.Id,
                CreatedAt = now.AddDays(-3),
                UpdatedAt = now.AddHours(-8),
                Variants =
                [
                    new ProductVariant { Id = Guid.NewGuid(), Sku = "KL-SHOE-WHT-41", Size = "41", Color = "Chalk White", ColorHex = "#F3F4F6", Price = 175.00m, StockQuantity = 12, CreatedAt = now, UpdatedAt = now },
                    new ProductVariant { Id = Guid.NewGuid(), Sku = "KL-SHOE-WHT-42", Size = "42", Color = "Chalk White", ColorHex = "#F3F4F6", Price = 175.00m, StockQuantity = 0, CreatedAt = now, UpdatedAt = now }
                ]
            },
            new()
            {
                Id = Guid.NewGuid(),
                CategoryId = shirts.Id,
                Name = "Heavyweight Organic Cotton Tee",
                Slug = "heavyweight-organic-cotton-tee",
                Brand = "Atelier Studio",
                Description = "280 GSM boxy-fit crew neck tee knitted from GOTS-certified organic cotton jersey.",
                BasePrice = 45.00m,
                Currency = "USD",
                Status = ProductStatus.Draft,
                AttributesJson = """{"material":"280 GSM Organic Cotton","fit":"Boxy / Oversized","collar":"Ribbed Crew Neck","season":"All Season"}""",
                CreatedById = admin?.Id,
                UpdatedById = admin?.Id,
                CreatedAt = now.AddDays(-2),
                UpdatedAt = now.AddDays(-1),
                Variants =
                [
                    new ProductVariant { Id = Guid.NewGuid(), Sku = "AT-TEE-SLT-M", Size = "M", Color = "Slate", ColorHex = "#64748B", Price = 45.00m, StockQuantity = 35, CreatedAt = now, UpdatedAt = now },
                    new ProductVariant { Id = Guid.NewGuid(), Sku = "AT-TEE-WHT-L", Size = "L", Color = "Off White", ColorHex = "#F8FAFC", Price = 45.00m, StockQuantity = 20, CreatedAt = now, UpdatedAt = now }
                ]
            },
            new()
            {
                Id = Guid.NewGuid(),
                CategoryId = bags.Id,
                Name = "Structured Grained Leather Tote",
                Slug = "structured-grained-leather-tote",
                Brand = "Maison Nord",
                Description = "Everyday carryall with padded 14-inch laptop sleeve, magnetic bridge closure, and reinforced base.",
                BasePrice = 220.00m,
                Currency = "USD",
                Status = ProductStatus.Archived,
                AttributesJson = """{"material":"Pebbled Calf Leather","compartments":"3 (incl. 14-inch laptop sleeve)","waterproof":"Splash Resistant","strapType":"Dual Top Handles"}""",
                CreatedById = admin?.Id,
                UpdatedById = admin?.Id,
                CreatedAt = now.AddDays(-7),
                UpdatedAt = now.AddDays(-3),
                Variants =
                [
                    new ProductVariant { Id = Guid.NewGuid(), Sku = "MN-BAG-ESP-OS", Size = "One Size", Color = "Espresso", ColorHex = "#4E3629", Price = 220.00m, StockQuantity = 0, IsActive = false, CreatedAt = now, UpdatedAt = now }
                ]
            }
        };

        db.Products.AddRange(products);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {CategoryCount} categories and {ProductCount} fashion products.", 5, products.Count);
    }
}
