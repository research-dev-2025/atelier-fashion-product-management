namespace FashionShop.Domain.Exceptions;

public abstract class AppException(string message, int statusCode, string errorCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string ErrorCode { get; } = errorCode;
}

public class NotFoundException(string resource, object key)
    : AppException($"{resource} with identifier '{key}' was not found.", 404, "not_found");

public class ConflictException(string message, string errorCode = "conflict")
    : AppException(message, 409, errorCode);

public class ConcurrencyConflictException(string resource, uint? currentVersion = null)
    : AppException(
        $"{resource} was modified by another request. Please reload the latest version and retry.",
        409,
        "concurrency_conflict")
{
    public uint? CurrentVersion { get; } = currentVersion;
}

public class BusinessRuleException(string message, string errorCode = "business_rule_violation")
    : AppException(message, 400, errorCode);

public class UnauthorizedException(string message = "Invalid credentials or authentication required.")
    : AppException(message, 401, "unauthorized");

public class ForbiddenException(string message = "You do not have permission to perform this action.")
    : AppException(message, 403, "forbidden");

public class PayloadTooLargeException(string message)
    : AppException(message, 413, "payload_too_large");

public class UnsupportedMediaTypeException(string message)
    : AppException(message, 415, "unsupported_media_type");
