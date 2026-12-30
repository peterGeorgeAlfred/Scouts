using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Scouts.Web.Data;

namespace Scouts.Web.Services.Audit;

/// <summary>
/// ACTION LOG pipeline: ActionLogMiddleware (one row per request) -> ActionLogQueue (in memory) -> ActionLogWriter (batches to DB).
/// Why a queue: requests never wait for, or fail because of, logging. If the app stops hard the last ~2 s may be lost.
/// Registered right after InternalCallMiddleware (outside the exception handler) so the logged status is the one the client
/// really got and the IP is the browser's, also for calls made by the Blazor UI (Services/InternalCall.cs).
/// Logged: API calls only (/api/*, /identity/*). NOT logged: CORS preflight (OPTIONS), the Blazor UI itself (pages, /_blazor
/// SignalR, /_framework, css, icons), /health (pinged while offline), /uploads files, /openapi.
/// Sign-in: the typed e-mail is stored (password never), so failed sign-ins show who was tried.
/// </summary>
public sealed class ActionLogMiddleware(RequestDelegate next, ActionLogQueue queue)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "/";
        var isApi = context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            || context.Request.Path.StartsWithSegments("/identity", StringComparison.OrdinalIgnoreCase);
        if (!isApi || HttpMethods.IsOptions(context.Request.Method))
        {
            await next(context);
            return;
        }

        var isSignIn = HttpMethods.IsPost(context.Request.Method) && path.StartsWith("/identity/login", StringComparison.OrdinalIgnoreCase);
        var typedEmail = isSignIn ? await ReadEmailAsync(context) : null;
        var watch = Stopwatch.StartNew();
        var threw = false;
        try { await next(context); }
        catch { threw = true; throw; }
        finally
        {
            var user = context.User;
            var signedIn = user.Identity?.IsAuthenticated == true;
            var operation = context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>()?.ActionName;
            queue.TryWrite(new ActionLog
            {
                UtcTime = DateTime.UtcNow,
                UserId = signedIn ? user.FindFirstValue(ClaimTypes.NameIdentifier) : null,
                UserEmail = Cut(signedIn ? user.Identity!.Name : typedEmail, 256),
                Method = context.Request.Method,
                Path = Cut(path, 400)!,
                Query = Cut(context.Request.QueryString.HasValue ? context.Request.QueryString.Value : null, 1000),
                Area = AreaOf(path),
                Operation = Cut(operation ?? (path.StartsWith("/identity/", StringComparison.OrdinalIgnoreCase) ? path["/identity/".Length..] : null), 100),
                StatusCode = threw ? StatusCodes.Status500InternalServerError : context.Response.StatusCode,
                DurationMs = (int)Math.Min(int.MaxValue, watch.ElapsedMilliseconds),
                Ip = context.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Cut(context.Request.Headers.UserAgent.ToString(), 400),
                TraceId = context.TraceIdentifier
            });
        }
    }

    // "/api/members/5" -> "members"; "/identity/login" -> "identity".
    private static string? AreaOf(string path)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return null;
        return Cut(parts[0].Equals("api", StringComparison.OrdinalIgnoreCase) && parts.Length > 1 ? parts[1].ToLowerInvariant() : parts[0].ToLowerInvariant(), 100);
    }

    /// <summary>Reads only the "email" field of the sign-in body, then rewinds it for Identity. Small bodies only.</summary>
    private static async Task<string?> ReadEmailAsync(HttpContext context)
    {
        if (context.Request.ContentLength is null or > 4096) return null;
        context.Request.EnableBuffering();
        try
        {
            using var doc = await JsonDocument.ParseAsync(context.Request.Body);
            return doc.RootElement.TryGetProperty("email", out var e) ? e.GetString() : null;
        }
        catch (JsonException) { return null; }
        finally { context.Request.Body.Position = 0; }
    }

    private static string? Cut(string? s, int max) => string.IsNullOrEmpty(s) ? null : s.Length <= max ? s : s[..max];
}

/// <summary>Bounded in-memory queue (singleton). When full (DB down for a long time) the oldest rows are dropped, never blocking requests.</summary>
public sealed class ActionLogQueue
{
    private readonly Channel<ActionLog> _channel = Channel.CreateBounded<ActionLog>(new BoundedChannelOptions(10_000) { FullMode = BoundedChannelFullMode.DropOldest });
    public bool TryWrite(ActionLog row) => _channel.Writer.TryWrite(row);
    public ChannelReader<ActionLog> Reader => _channel.Reader;
}

/// <summary>
/// Writes queued ActionLog rows in batches (up to 200, at least every 2 s) with its own DbContext scope.
/// Optional retention: Audit:ActionLogRetentionDays (0 / missing = keep forever) - old action log rows are deleted once a day.
/// The audit trail itself is never deleted automatically.
/// </summary>
public sealed class ActionLogWriter(ActionLogQueue queue, IServiceScopeFactory scopes, IConfiguration configuration, ILogger<ActionLogWriter> log) : BackgroundService
{
    private DateTime _nextCleanupUtc = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<ActionLog>(200);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await queue.Reader.WaitToReadAsync(stoppingToken);
                var deadline = DateTime.UtcNow.AddSeconds(2);
                while (batch.Count < 200 && DateTime.UtcNow < deadline)
                {
                    while (batch.Count < 200 && queue.Reader.TryRead(out var row)) batch.Add(row);
                    if (batch.Count < 200) await Task.Delay(250, stoppingToken);
                }
            }
            catch (OperationCanceledException) { break; }
            await FlushAsync(batch, CancellationToken.None);
            await CleanupAsync(stoppingToken);
        }
        while (queue.Reader.TryRead(out var rest)) batch.Add(rest); // shutting down: write what is left
        await FlushAsync(batch, CancellationToken.None);
    }

    private async Task FlushAsync(List<ActionLog> batch, CancellationToken ct)
    {
        if (batch.Count == 0) return;
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.ActionLogs.AddRange(batch);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) { log.LogError(ex, "Writing {Count} action log row(s) failed; they are dropped", batch.Count); }
        batch.Clear();
    }

    private async Task CleanupAsync(CancellationToken ct)
    {
        var days = configuration.GetValue("Audit:ActionLogRetentionDays", 0);
        if (days <= 0 || DateTime.UtcNow < _nextCleanupUtc) return;
        _nextCleanupUtc = DateTime.UtcNow.AddDays(1);
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cutoff = DateTime.UtcNow.AddDays(-days);
            var deleted = await db.ActionLogs.Where(x => x.UtcTime < cutoff).ExecuteDeleteAsync(ct);
            if (deleted > 0) log.LogInformation("Deleted {Count} action log row(s) older than {Days} days", deleted, days);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { log.LogError(ex, "Action log cleanup failed"); }
    }
}
