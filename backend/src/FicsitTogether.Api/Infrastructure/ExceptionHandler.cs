using System.Text.Json;
using FicsitTogether.Api.Auth;
using FicsitTogether.Core.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;

namespace FicsitTogether.Api.Infrastructure;

/// <summary>Turns exceptions into a response. The text of an unexpected one can say too much, so that is only sent during development.</summary>
internal sealed class ExceptionHandler(IHostEnvironment environment, ILogger<ExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (context.RequestAborted.IsCancellationRequested) return true; // Nobody is waiting for an answer anymore

        var (status, body) = ToResponse(exception);
        if (status == StatusCodes.Status500InternalServerError)
            logger.UnexpectedError(exception, context.Request.Method, context.Request.Path, context.GetUser()?.Id);

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(body, body.GetType(), cancellationToken);
        return true;
    }

    private (int Status, object Body) ToResponse(Exception exception) => exception switch
    {
        ForbiddenException => (StatusCodes.Status403Forbidden, new ErrorResponse(exception.Message)),
        BadRequestException => (StatusCodes.Status400BadRequest, new MessageResponse(exception.Message)),
        UnauthorizedException => (StatusCodes.Status401Unauthorized, new MessageResponse(exception.Message)),
        NotFoundException => (StatusCodes.Status404NotFound, new MessageResponse(exception.Message)),
        UnsupportedMediaTypeException => (StatusCodes.Status415UnsupportedMediaType, new MessageResponse(exception.Message)),

        ValidationException validation => (StatusCodes.Status400BadRequest, new ValidationErrorResponse(
            validation.Errors.Select(error => new ValidationErrorDetail(JsonNamingPolicy.CamelCase.ConvertName(error.PropertyName), error.ErrorMessage)))),

        // The route or body could not be read, for example because an id is not a UUID
        BadHttpRequestException { InnerException: JsonException json } => (StatusCodes.Status400BadRequest, new ValidationErrorResponse(
            [new ValidationErrorDetail(json.Path?.TrimStart('$').TrimStart('.') ?? "", "Invalid value")])),
        BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } =>
            (StatusCodes.Status400BadRequest, new MessageResponse("The request is too large.")),
        BadHttpRequestException badRequest => (badRequest.StatusCode, new ValidationErrorResponse(
            [new ValidationErrorDetail("", "The request is not valid")])),

        _ => (StatusCodes.Status500InternalServerError, new MessageResponse(
            environment.IsDevelopment() ? exception.Message : "Internal Server Error")),
    };
}
