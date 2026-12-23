using FashionShop.Application.Interfaces;
using FashionShop.Domain.Entities;
using FashionShop.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FashionShop.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IApplicationDbContext
{
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var isNpgsql = Database.IsNpgsql();

        modelBuilder.ApplyConfiguration(new RoleConfiguration());
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new CategoryConfiguration(isNpgsql));
        modelBuilder.ApplyConfiguration(new ProductConfiguration(isNpgsql));
        modelBuilder.ApplyConfiguration(new ProductVariantConfiguration(isNpgsql));
        modelBuilder.ApplyConfiguration(new ProductImageConfiguration(isNpgsql));

        // SQLite cannot ORDER BY DateTimeOffset natively; store UTC ticks for test parity with Postgres timestamptz
        if (!isNpgsql)
        {
            var converter = new ValueConverter<DateTimeOffset, long>(
                v => v.UtcTicks,
                v => new DateTimeOffset(v, TimeSpan.Zero));

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var prop in entityType.GetProperties())
                {
                    if (prop.ClrType == typeof(DateTimeOffset))
                        prop.SetValueConverter(converter);
                }
            }
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (!Database.IsNpgsql())
        {
            foreach (var entry in ChangeTracker.Entries<Product>())
            {
                if (entry.State == EntityState.Added)
                    entry.Entity.RowVersion = 1;
                else if (entry.State == EntityState.Modified)
                    entry.Entity.RowVersion = entry.OriginalValues.GetValue<uint>(nameof(Product.RowVersion)) + 1;
            }

            foreach (var entry in ChangeTracker.Entries<ProductVariant>())
            {
                if (entry.State == EntityState.Added)
                    entry.Entity.RowVersion = 1;
                else if (entry.State == EntityState.Modified)
                    entry.Entity.RowVersion = entry.OriginalValues.GetValue<uint>(nameof(ProductVariant.RowVersion)) + 1;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
