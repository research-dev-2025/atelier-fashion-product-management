using FashionShop.Domain.Entities;

namespace FashionShop.Application.Interfaces;

public sealed record JwtTokenResult(string AccessToken, DateTimeOffset ExpiresAt);

public interface IJwtTokenService
{
    JwtTokenResult GenerateToken(User user, string roleName);
}

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    string? Role { get; }
    bool IsAuthenticated { get; }
}
