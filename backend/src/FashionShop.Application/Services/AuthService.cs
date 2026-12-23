using FashionShop.Application.DTOs;
using FashionShop.Application.Interfaces;
using FashionShop.Domain.Entities;
using FashionShop.Domain.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FashionShop.Application.Services;

public interface IAuthService
{
    Task<AuthResponseDto> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<UserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct = default);
}

public sealed class AuthService(
    IApplicationDbContext db,
    IJwtTokenService jwtTokenService,
    IPasswordHasher<User> passwordHasher,
    IValidator<LoginRequest> loginValidator,
    ILogger<AuthService> logger) : IAuthService
{
    public async Task<AuthResponseDto> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        await loginValidator.ValidateAndThrowAsync(request, ct);

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

        if (user is null || !user.IsActive)
        {
            logger.LogWarning("Failed login attempt for email {Email}", normalizedEmail);
            throw new UnauthorizedException("Invalid email or password.");
        }

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            logger.LogWarning("Invalid password for user {UserId}", user.Id);
            throw new UnauthorizedException("Invalid email or password.");
        }

        var token = jwtTokenService.GenerateToken(user, user.Role.Name);
        logger.LogInformation("User {UserId} ({Role}) authenticated successfully", user.Id, user.Role.Name);

        return new AuthResponseDto(
            token.AccessToken,
            token.ExpiresAt,
            new UserDto(user.Id, user.Email, user.FullName, user.Role.Name));
    }

    public async Task<UserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive)
            .Select(u => new UserDto(u.Id, u.Email, u.FullName, u.Role.Name))
            .FirstOrDefaultAsync(ct);

        return user ?? throw new UnauthorizedException("User session is no longer valid.");
    }
}
