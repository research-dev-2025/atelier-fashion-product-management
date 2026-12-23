using FashionShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FashionShop.Infrastructure.Persistence.Configurations;

public sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("roles");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).HasColumnName("id");
        builder.Property(r => r.Name).HasColumnName("name").HasMaxLength(50).IsRequired();
        builder.Property(r => r.Description).HasColumnName("description").HasMaxLength(255);
        builder.Property(r => r.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(r => r.Name).IsUnique().HasDatabaseName("ux_roles_name");
    }
}

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).HasColumnName("id");
        builder.Property(u => u.Email).HasColumnName("email").HasMaxLength(255).IsRequired();
        builder.Property(u => u.PasswordHash).HasColumnName("password_hash").HasMaxLength(255).IsRequired();
        builder.Property(u => u.FullName).HasColumnName("full_name").HasMaxLength(150).IsRequired();
        builder.Property(u => u.RoleId).HasColumnName("role_id").IsRequired();
        builder.Property(u => u.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
        builder.Property(u => u.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(u => u.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.HasIndex(u => u.Email).IsUnique().HasDatabaseName("ux_users_email");

        builder.HasOne(u => u.Role)
            .WithMany(r => r.Users)
            .HasForeignKey(u => u.RoleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CategoryConfiguration(bool isNpgsql) : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id");
        builder.Property(c => c.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
        builder.Property(c => c.Slug).HasColumnName("slug").HasMaxLength(180).IsRequired();
        builder.Property(c => c.Description).HasColumnName("description").HasMaxLength(500);
        builder.Property(c => c.ParentCategoryId).HasColumnName("parent_category_id");

        var schemaProp = builder.Property(c => c.AttributeSchemaJson)
            .HasColumnName("attribute_schema")
            .IsRequired();
        if (isNpgsql)
            schemaProp.HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb");
        else
            schemaProp.HasDefaultValue("[]");

        builder.Property(c => c.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(c => c.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.HasIndex(c => c.Slug).IsUnique().HasDatabaseName("ux_categories_slug");

        builder.HasOne(c => c.ParentCategory)
            .WithMany(c => c.Children)
            .HasForeignKey(c => c.ParentCategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProductConfiguration(bool isNpgsql) : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", t =>
        {
            t.HasCheckConstraint("ck_products_base_price_non_negative", "base_price >= 0");
            t.HasCheckConstraint("ck_products_status_valid", "status IN ('Draft', 'Active', 'Archived')");
        });

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id");
        builder.Property(p => p.CategoryId).HasColumnName("category_id").IsRequired();
        builder.Property(p => p.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(p => p.Slug).HasColumnName("slug").HasMaxLength(220).IsRequired();
        builder.Property(p => p.Brand).HasColumnName("brand").HasMaxLength(100).IsRequired();
        builder.Property(p => p.Description).HasColumnName("description").HasMaxLength(4000);
        builder.Property(p => p.BasePrice).HasColumnName("base_price").HasPrecision(18, 2).IsRequired();
        builder.Property(p => p.Currency).HasColumnName("currency").HasMaxLength(3).HasDefaultValue("USD").IsRequired();
        builder.Property(p => p.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();

        var attrProp = builder.Property(p => p.AttributesJson)
            .HasColumnName("attributes")
            .IsRequired();
        if (isNpgsql)
            attrProp.HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb");
        else
            attrProp.HasDefaultValue("{}");

        builder.Property(p => p.IsDeleted).HasColumnName("is_deleted").HasDefaultValue(false).IsRequired();

        if (isNpgsql)
        {
            // Maps natively to PostgreSQL system column 'xmin' for zero-overhead Optimistic Concurrency
            builder.Property(p => p.RowVersion).IsRowVersion();
        }
        else
        {
            builder.Property(p => p.RowVersion).HasColumnName("row_version").IsConcurrencyToken();
        }

        builder.Property(p => p.CreatedById).HasColumnName("created_by_id");
        builder.Property(p => p.UpdatedById).HasColumnName("updated_by_id");
        builder.Property(p => p.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(p => p.UpdatedAt).HasColumnName("updated_at").IsRequired();

        // Global Query Filter for Soft Delete
        builder.HasQueryFilter(p => !p.IsDeleted);

        var activeFilter = isNpgsql ? "is_deleted = false" : "is_deleted = 0";

        builder.HasIndex(p => p.Slug)
            .IsUnique()
            .HasFilter(activeFilter)
            .HasDatabaseName("ux_products_slug_active");

        builder.HasIndex(p => new { p.CategoryId, p.Status, p.CreatedAt })
            .HasFilter(activeFilter)
            .HasDatabaseName("ix_products_filter");

        builder.HasIndex(p => p.BasePrice)
            .HasFilter(activeFilter)
            .HasDatabaseName("ix_products_base_price");

        if (isNpgsql)
        {
            builder.HasIndex(p => p.AttributesJson)
                .HasMethod("gin")
                .HasDatabaseName("ix_products_attributes_gin");
        }

        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.CreatedBy)
            .WithMany()
            .HasForeignKey(p => p.CreatedById)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(p => p.UpdatedBy)
            .WithMany()
            .HasForeignKey(p => p.UpdatedById)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class ProductVariantConfiguration(bool isNpgsql) : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("product_variants", t =>
        {
            t.HasCheckConstraint("ck_product_variants_price_non_negative", "price >= 0");
            t.HasCheckConstraint("ck_product_variants_stock_non_negative", "stock_quantity >= 0");
        });

        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).HasColumnName("id");
        builder.Property(v => v.ProductId).HasColumnName("product_id").IsRequired();
        builder.Property(v => v.Sku).HasColumnName("sku").HasMaxLength(64).IsRequired();
        builder.Property(v => v.Size).HasColumnName("size").HasMaxLength(30).IsRequired();
        builder.Property(v => v.Color).HasColumnName("color").HasMaxLength(50).IsRequired();
        builder.Property(v => v.ColorHex).HasColumnName("color_hex").HasMaxLength(7);
        builder.Property(v => v.Price).HasColumnName("price").HasPrecision(18, 2).IsRequired();
        builder.Property(v => v.StockQuantity).HasColumnName("stock_quantity").IsRequired();

        var attrProp = builder.Property(v => v.AttributesJson)
            .HasColumnName("attributes")
            .IsRequired();
        if (isNpgsql)
            attrProp.HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb");
        else
            attrProp.HasDefaultValue("{}");

        builder.Property(v => v.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();

        if (isNpgsql)
        {
            builder.Property(v => v.RowVersion).IsRowVersion();
        }
        else
        {
            builder.Property(v => v.RowVersion).HasColumnName("row_version").IsConcurrencyToken();
        }

        builder.Property(v => v.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(v => v.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.HasIndex(v => v.Sku).IsUnique().HasDatabaseName("ux_product_variants_sku");
        builder.HasIndex(v => new { v.ProductId, v.Size, v.Color }).HasDatabaseName("ix_product_variants_product_size_color");

        builder.HasOne(v => v.Product)
            .WithMany(p => p.Variants)
            .HasForeignKey(v => v.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ProductImageConfiguration(bool isNpgsql) : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        builder.ToTable("product_images", t =>
        {
            t.HasCheckConstraint("ck_product_images_size_positive", "size_bytes > 0");
        });

        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).HasColumnName("id");
        builder.Property(i => i.ProductId).HasColumnName("product_id").IsRequired();
        builder.Property(i => i.Url).HasColumnName("url").HasMaxLength(500).IsRequired();
        builder.Property(i => i.FileName).HasColumnName("file_name").HasMaxLength(255).IsRequired();
        builder.Property(i => i.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
        builder.Property(i => i.SizeBytes).HasColumnName("size_bytes").IsRequired();
        builder.Property(i => i.AltText).HasColumnName("alt_text").HasMaxLength(255);
        builder.Property(i => i.SortOrder).HasColumnName("sort_order").HasDefaultValue(0).IsRequired();
        builder.Property(i => i.IsPrimary).HasColumnName("is_primary").HasDefaultValue(false).IsRequired();
        builder.Property(i => i.CreatedAt).HasColumnName("created_at").IsRequired();

        var primaryFilter = isNpgsql ? "is_primary = true" : "is_primary = 1";
        builder.HasIndex(i => i.ProductId)
            .IsUnique()
            .HasFilter(primaryFilter)
            .HasDatabaseName("ux_product_images_primary");

        builder.HasOne(i => i.Product)
            .WithMany(p => p.Images)
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
