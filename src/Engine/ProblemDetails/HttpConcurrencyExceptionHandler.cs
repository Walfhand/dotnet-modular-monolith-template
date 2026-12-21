using Engine.EFCore;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Engine.ProblemDetails;

internal sealed class HttpConcurrencyExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var matched = FindHandledException(exception);
        if (matched is null) return false;

        var (statusCode, title, code) = matched switch
        {
            IfMatchHeaderInvalidException => (
                StatusCodes.Status400BadRequest,
                "Invalid precondition header",
                "http.if_match_invalid"),
            DbUpdateConcurrencyException => (
                IfMatchConcurrencyInterceptor.TryParseIfMatch(httpContext.Request.Headers.IfMatch, out var expected) && expected is not null
                    ? StatusCodes.Status412PreconditionFailed
                    : StatusCodes.Status409Conflict,
                "Concurrency conflict",
                "http.concurrency_conflict"),
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } => (
                StatusCodes.Status409Conflict,
                "Concurrency conflict",
                "http.concurrency_conflict"),
            _ => throw new InvalidOperationException("Unexpected concurrency exception.")
        };

        var problemDetails = new Microsoft.AspNetCore.Mvc.ProblemDetails
        {
            Status = statusCode,
            Title = title
        };
        problemDetails.Extensions["code"] = code;

        httpContext.Response.StatusCode = statusCode;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = matched,
            ProblemDetails = problemDetails
        });
    }

    private static Exception? FindHandledException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is IfMatchHeaderInvalidException or DbUpdateConcurrencyException
                or PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
                return current;
        }

        return null;
    }
}
