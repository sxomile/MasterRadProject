using Microsoft.AspNetCore.Diagnostics;

namespace MasterRad.Api.Infrastructure;

/// <summary>Turns the application's own exceptions into HTTP responses; anything else stays a 500.</summary>
public class ApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        int? statusCode = exception switch
        {
            NotFoundException => StatusCodes.Status404NotFound,
            ConflictException => StatusCodes.Status409Conflict,
            _ => null
        };

        if (statusCode is null)
        {
            return false;
        }

        await Results.Problem(detail: exception.Message, statusCode: statusCode).ExecuteAsync(httpContext);
        return true;
    }
}
