namespace FicsitTogether.Api.Infrastructure;

// What the frontend gets when something is wrong. It shows Message to the user

internal sealed record MessageResponse(string Message);

internal sealed record ErrorResponse(string Error);

internal sealed record ValidationErrorResponse(IEnumerable<ValidationErrorDetail> Details, string Error = "Validation failed");

internal sealed record ValidationErrorDetail(string Field, string Message);
