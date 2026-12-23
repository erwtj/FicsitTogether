namespace FicsitTogether.Core.Common;

/// <summary>A failure that the user may see. Every other exception ends up as a generic error 500.</summary>
public abstract class AppException(string message) : Exception(message);

public sealed class BadRequestException(string message) : AppException(message);

public sealed class UnauthorizedException(string message = "Unauthorized") : AppException(message);

public sealed class ForbiddenException(string message) : AppException(message);

public sealed class NotFoundException(string message) : AppException(message);

public sealed class UnsupportedMediaTypeException(string message) : AppException(message);
