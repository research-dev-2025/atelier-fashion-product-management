using FashionShop.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FashionShop.Tests;

public sealed class CustomWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly string _tempUploadDir = Path.Combine(Path.GetTempPath(), $"atelier-tests-{Guid.NewGuid():N}");

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        Directory.CreateDirectory(_tempUploadDir);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("DatabaseProvider", "Sqlite");
        builder.UseSetting("ConnectionStrings:DefaultConnection", "DataSource=:memory:");
        builder.UseSetting("ConnectionStrings:Redis", "");
        builder.UseSetting("Storage:UploadPath", _tempUploadDir);
        builder.UseSetting("Jwt:Secret", "test_secret_key_that_is_well_over_32_characters_long_12345");
        builder.UseSetting("Seed:Enabled", "true");
        builder.UseSetting("Seed:AdminEmail", "admin@atelier.vn");
        builder.UseSetting("Seed:AdminPassword", "ChangeMeAdmin!2026");
        builder.UseSetting("Seed:StaffEmail", "staff@atelier.vn");
        builder.UseSetting("Seed:StaffPassword", "ChangeMeStaff!2026");
        builder.UseSetting("Seed:ViewerEmail", "viewer@atelier.vn");
        builder.UseSetting("Seed:ViewerPassword", "ChangeMeViewer!2026");

        builder.ConfigureServices(services =>
        {
            var descriptors = services
                .Where(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                            d.ServiceType.FullName?.Contains("IDbContextOptionsConfiguration") == true)
                .ToList();
            foreach (var d in descriptors)
                services.Remove(d);

            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
        });
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _connection.DisposeAsync();
        if (Directory.Exists(_tempUploadDir))
            Directory.Delete(_tempUploadDir, recursive: true);
    }
}
