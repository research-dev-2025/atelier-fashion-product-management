namespace FashionShop.Application.DTOs;

public sealed record LoginRequest(string Email, string Password);

public sealed record UserDto(
    Guid Id,
    string Email,
    string FullName,
    string Role);

public sealed record AuthResponseDto(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    UserDto User);
