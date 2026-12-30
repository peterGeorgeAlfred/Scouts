using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Scouts.Web.Services;

/// <summary>
/// ONE place that turns any unhandled exception into a clean ProblemDetails JSON response (registered in Program.cs).
/// Why: without it the client got an HTML error page (dev) or an empty 500 and had nothing sensible to show.
///  - Database unreachable              -> 503 (client shows "service temporarily unavailable" + retries)
///  - DbUpdateException (FK / unique)   -> 409 (data is in use / conflicts)
///  - Bad request body                  -> 400
///  - Client disconnected               -> nothing written (nobody is listening)
///  - Anything else                     -> 500, logged with the stack trace
/// Stack traces and exception messages are NEVER sent to the client; Detail carries the message only in Development.
/// The client never shows 5xx text anyway: it maps status codes to translated messages (Scouts.Web.Client/Services/ApiErrors.cs).
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problems, ILogger<GlobalExceptionHandler> log, IHostEnvironment env) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && http.RequestAborted.IsCancellationRequested)
        {
            http.Response.StatusCode = 499; // client closed the request: log nothing, send nothing
            return true;
        }

        var (status, title) = exception switch
        {
            BadHttpRequestException bad => (bad.StatusCode, "The request is not valid."),
            _ when IsDatabaseUnavailable(exception) => (StatusCodes.Status503ServiceUnavailable, "The database is temporarily unavailable."),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "The data was changed by someone else. Reload and try again."),
            DbUpdateException => (StatusCodes.Status409Conflict, "The data is in use or conflicts with existing data."),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.")
        };

        if (status >= 500) log.LogError(exception, "Unhandled exception on {Method} {Path}", http.Request.Method, http.Request.Path);
        else log.LogWarning(exception, "Request failed with {Status} on {Method} {Path}", status, http.Request.Method, http.Request.Path);

        http.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = { Status = status, Title = title, Detail = env.IsDevelopment() ? exception.Message : null }
        });
    }

    // SQL Server connection-level error numbers (server not found, timeout, network, login to DB, Azure throttling).
    private static readonly HashSet<int> ConnectionErrors = [-2, 2, 53, 121, 233, 4060, 10053, 10054, 10060, 10061, 11001, 40197, 40501, 40613];

    /// <summary>True when the database could not be reached (retries exhausted or a connection error), not for normal SQL errors like FK violations.</summary>
    private static bool IsDatabaseUnavailable(Exception exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
        {
            if (e is RetryLimitExceededException) return true;
            if (e is SqlException sql && ConnectionErrors.Contains(sql.Number)) return true;
        }
        return false;
    }
}
