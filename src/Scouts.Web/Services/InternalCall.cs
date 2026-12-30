using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Scouts.Web.Services;

/// <summary>
/// The Blazor UI (Client/) calls this app's own /api over HTTP, from the SERVER. Without help every such call would look
/// like it came from 127.0.0.1 with no browser: the action log would lose the user's real IP and device.
///  - Client/Services/ApiHttpHandler (and TokenRefresher) add <see cref="SecretHeader"/> + <see cref="ClientIpHeader"/> +
///    the browser's User-Agent to each internal call.
///  - <see cref="InternalCallMiddleware"/> (first in Program.cs) trusts the forwarded IP ONLY when the secret matches.
///    The secret is random per process and never leaves the server, so outside callers cannot fake an IP with it.
///  - Internal calls are also exempt from HTTPS redirection (a redirect would drop the bearer header), so
///    Api:InternalBaseUrl may point at plain http://localhost:port behind a proxy.
/// </summary>
public static class InternalCall
{
    public const string SecretHeader = "X-Scouts-Internal";
    public const string ClientIpHeader = "X-Scouts-Client-Ip";
    private const string ItemKey = "Scouts.InternalCall";

    public static readonly string Secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    /// <summary>True for a request sent by the Blazor UI of this same process (set by InternalCallMiddleware).</summary>
    public static bool IsInternal(HttpContext context) => context.Items.ContainsKey(ItemKey);

    /// <summary>Adds the internal-call headers to an outgoing request (used by the UI's HTTP pipeline).</summary>
    public static void Stamp(HttpRequestMessage request, string? clientIp, string? userAgent)
    {
        request.Headers.Remove(SecretHeader);
        request.Headers.TryAddWithoutValidation(SecretHeader, Secret);
        if (!string.IsNullOrWhiteSpace(clientIp)) { request.Headers.Remove(ClientIpHeader); request.Headers.TryAddWithoutValidation(ClientIpHeader, clientIp); }
        if (!string.IsNullOrWhiteSpace(userAgent)) { request.Headers.UserAgent.Clear(); request.Headers.TryAddWithoutValidation("User-Agent", userAgent); }
    }

    internal static void Mark(HttpContext context) => context.Items[ItemKey] = true;

    internal static bool HasValidSecret(HttpContext context) =>
        context.Request.Headers.TryGetValue(SecretHeader, out var value) && value.Count == 1
        && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(value.ToString()), Encoding.ASCII.GetBytes(Secret));
}

/// <summary>See <see cref="InternalCall"/>. Registered FIRST so the action log and everything else see the real client IP.</summary>
public sealed class InternalCallMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (InternalCall.HasValidSecret(context))
        {
            InternalCall.Mark(context);
            if (IPAddress.TryParse(context.Request.Headers[InternalCall.ClientIpHeader].ToString(), out var ip))
                context.Connection.RemoteIpAddress = ip;
        }
        // Never let these headers reach controllers/logs (and ignore a forged IP header without the secret).
        context.Request.Headers.Remove(InternalCall.SecretHeader);
        context.Request.Headers.Remove(InternalCall.ClientIpHeader);
        return next(context);
    }
}
