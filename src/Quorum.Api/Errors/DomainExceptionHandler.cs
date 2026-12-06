using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Quorum.Domain;

namespace Quorum.Api.Errors;

/// <summary>
/// Turns rule failures into RFC 9457 problem details: invalid input 400, conflicts 409, broken business rules 422.
/// Database conflicts map to 409 too, because they mean another request changed the same data first.
/// </summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, errors) = exception switch
        {
            DomainException e => (StatusFor(e.Kind), e.Message, e.Errors),
            DbUpdateConcurrencyException =>
                (StatusCodes.Status409Conflict, "This was changed elsewhere. Reload it and try again.", null),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                (StatusCodes.Status409Conflict, "This was saved elsewhere at the same time. Reload it and try again.", null),
            _ => (0, string.Empty, null),
        };
        if (status == 0)
        {
            return false;
        }

        ProblemDetails problem = errors is { Count: > 0 }
            ? new ValidationProblemDetails(errors.ToDictionary()) { Title = title, Status = status }
            : new ProblemDetails { Title = title, Status = status };
        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static int StatusFor(DomainErrorKind kind) => kind switch
    {
        DomainErrorKind.Invalid => StatusCodes.Status400BadRequest,
        DomainErrorKind.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status422UnprocessableEntity,
    };
}
