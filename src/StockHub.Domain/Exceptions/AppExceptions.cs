namespace StockHub.Domain.Exceptions;

/// <summary>
/// Base exception for domain and application errors mapped to RFC 7807 ProblemDetails.
/// </summary>
public abstract class AppException : Exception
{
    public int StatusCode { get; }
    public string Title { get; }

    protected AppException(int statusCode, string title, string message)
        : base(message)
    {
        StatusCode = statusCode;
        Title = title;
    }
}

public sealed class BadRequestException : AppException
{
    public BadRequestException(string message)
        : base(400, "Bad Request", message) { }
}

public sealed class UnauthorizedException : AppException
{
    public UnauthorizedException(string message = "Unauthorized access.")
        : base(401, "Unauthorized", message) { }
}

public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message = "You do not have permission to access this resource.")
        : base(403, "Forbidden", message) { }
}

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message)
        : base(404, "Not Found", message) { }
}

public sealed class ConflictException : AppException
{
    public ConflictException(string message)
        : base(409, "Conflict", message) { }
}
