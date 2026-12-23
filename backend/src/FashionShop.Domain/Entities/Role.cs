namespace FashionShop.Domain.Entities;

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Staff = "Staff";
    public const string Viewer = "Viewer";
}

public class Role
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<User> Users { get; set; } = new List<User>();
}
