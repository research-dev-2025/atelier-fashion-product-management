using FashionShop.Domain.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FashionShop.Api.Middleware;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = MapException(httpContext, exception);
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        httpContext.Response.ContentType = "application/problem+json";

        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }

    private ProblemDetails MapException(HttpContext context, Exception exception)
    {
        var traceId = context.TraceIdentifier;

        switch (exception)
        {
            case ValidationException validationEx:
            {
                logger.LogWarning("Validation failed for {Path}: {Count} errors", context.Request.Path, validationEx.Errors.Count());
                var errors = validationEx.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

                var details = new ValidationProblemDetails(errors)
                {
                    Type = "https://httpstatuses.com/400",
                    Title = "Validation Failed",
                    Status = StatusCodes.Status400BadRequest,
                    Detail = "One or more validation errors occurred.",
                    Instance = context.Request.Path
                };
                details.Extensions["errorCode"] = "validation_failed";
                details.Extensions["traceId"] = traceId;
                return details;
            }

            case ConcurrencyConflictException concurrencyEx:
            {
                logger.LogWarning("Concurrency conflict at {Path}: {Message}", context.Request.Path, concurrencyEx.Message);
                var details = CreateProblem(
                    StatusCodes.Status409Conflict,
                    "Concurrency Conflict",
                    concurrencyEx.Message,
                    concurrencyEx.ErrorCode,
                    context.Request.Path,
                    traceId);
                if (concurrencyEx.CurrentVersion.HasValue)
                    details.Extensions["currentVersion"] = concurrencyEx.CurrentVersion.Value;
                return details;
            }

            case AppException appEx:
            {
                logger.LogWarning("Domain exception ({Code}) at {Path}: {Message}", appEx.ErrorCode, context.Request.Path, appEx.Message);
                return CreateProblem(appEx.StatusCode, GetTitle(appEx.StatusCode), appEx.Message, appEx.ErrorCode, context.Request.Path, traceId);
            }

            case DbUpdateConcurrencyException:
            {
                logger.LogWarning("EF Core DbUpdateConcurrencyException at {Path}", context.Request.Path);
                return CreateProblem(
                    StatusCodes.Status409Conflict,
                    "Concurrency Conflict",
                    "The record was modified by another request. Please reload the latest version and try again.",
                    "concurrency_conflict",
                    context.Request.Path,
                    traceId);
            }

            case DbUpdateException dbEx when IsUniqueViolation(dbEx):
            {
                logger.LogWarning(dbEx, "Database unique constraint violation at {Path}", context.Request.Path);
                return CreateProblem(
                    StatusCodes.Status409Conflict,
                    "Duplicate Resource",
                    "A record with the same unique identifier (e.g., SKU, slug, or email) already exists.",
                    "duplicate_resource",
                    context.Request.Path,
                    traceId);
            }

            case DbUpdateException dbEx when IsCheckViolation(dbEx):
            {
                logger.LogWarning(dbEx, "Database check constraint violation at {Path}", context.Request.Path);
                return CreateProblem(
                    StatusCodes.Status400BadRequest,
                    "Constraint Violation",
                    "The submitted values violate data integrity rules (e.g., negative price or stock).",
                    "constraint_violation",
                    context.Request.Path,
                    traceId);
            }

            default:
            {
                logger.LogError(exception, "Unhandled exception at {Path} (TraceId: {TraceId})", context.Request.Path, traceId);
                return CreateProblem(
                    StatusCodes.Status500InternalServerError,
                    "Internal Server Error",
                    "An unexpected error occurred while processing your request.",
                    "internal_server_error",
                    context.Request.Path,
                    traceId);
            }
        }
    }

    private static ProblemDetails CreateProblem(int status, string title, string detail, string errorCode, string instance, string traceId)
    {
        var problem = new ProblemDetails
        {
            Type = $"https://httpstatuses.com/{status}",
            Title = title,
            Status = status,
            Detail = detail,
            Instance = instance
        };
        problem.Extensions["errorCode"] = errorCode;
        problem.Extensions["traceId"] = traceId;
        return problem;
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        if (ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation)
            return true;
        return ex.InnerException?.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static bool IsCheckViolation(DbUpdateException ex)
    {
        if (ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.CheckViolation)
            return true;
        return ex.InnerException?.Message.Contains("CHECK constraint failed", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static string GetTitle(int status) => status switch
    {
        400 => "Bad Request",
        401 => "Unauthorized",
        403 => "Forbidden",
        404 => "Not Found",
        409 => "Conflict",
        413 => "Payload Too Large",
        415 => "Unsupported Media Type",
        _ => "Request Error"
    };
}
