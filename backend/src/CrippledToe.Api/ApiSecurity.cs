using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace CrippledToe.Api;

/// <summary>CORS, rate and size limits, security headers and HTTPS for every endpoint.</summary>
internal static class ApiSecurity
{
    /// <summary>Rate-limit policy for endpoints that take an exchange key or a wallet address, which is checked elsewhere first.</summary>
    public const string CredentialsPolicy = "credentials";

    /// <summary>Each news read can cost an LLM call, so it gets its own, tighter limit.</summary>
    public const string NewsPolicy = "news";

    /// <summary>Far more than any request holds; the default of 30 MB would let strangers fill a small server's memory.</summary>
    internal const int MaxRequestBytes = 64 * 1024;

    /// <summary>The network part (/64) of an address: the least a provider gives one connection.</summary>
    private const int IPv6NetworkBytes = 8;

    private const int RequestsPerMinute = 300;
    private const int CredentialAttemptsPerMinute = 10;
    private const int NewsReadsPerMinute = 30;

    public static IServiceCollection AddApiSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        // Loopback origins (the web build on this machine) plus the deployed web app, from Cors:Origins.
        var origins = configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
        services.AddCors(o => o.AddDefaultPolicy(p => p
            .SetIsOriginAllowed(origin => IsAllowedOrigin(origin, origins))
            .WithMethods("GET", "POST", "PUT", "DELETE")
            .AllowAnyHeader()));

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(ClientKey(context.Connection.RemoteIpAddress), _ => PerMinute(RequestsPerMinute)));
            o.AddPolicy(CredentialsPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(ClientKey(context.Connection.RemoteIpAddress), _ => PerMinute(CredentialAttemptsPerMinute)));
            o.AddPolicy(NewsPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(ClientKey(context.Connection.RemoteIpAddress), _ => PerMinute(NewsReadsPerMinute)));
        });
        // Only a proxy on this machine is believed (the default), so nobody can make up an address.
        services.Configure<ForwardedHeadersOptions>(o =>
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
        services.Configure<KestrelServerOptions>(o => o.Limits.MaxRequestBodySize = MaxRequestBytes);
        services.AddHsts(o => o.MaxAge = TimeSpan.FromDays(365));
        return services;
    }

    public static WebApplication UseApiSecurity(this WebApplication app)
    {
        // First: https redirects, rate limits and setup mode all need the real client behind the proxy.
        app.UseForwardedHeaders();
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }
        app.Use(AddSecurityHeaders);
        // Before the rate limiter, so the web app can read a 429 and preflights don't count.
        app.UseCors();
        app.UseRateLimiter();
        return app;
    }

    private static Task AddSecurityHeaders(HttpContext context, Func<Task> next)
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
        // Balances and keys must never sit in a browser or proxy cache.
        if (context.Request.Path.StartsWithSegments("/api")) headers.CacheControl = "no-store";
        return next();
    }

    private static bool IsAllowedOrigin(string origin, string[] configured) =>
        configured.Contains(origin, StringComparer.OrdinalIgnoreCase) ||
        (Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.IsLoopback);

    /// <summary>All addresses of one IPv6 network count as one client, or a new address would mean new login attempts.</summary>
    internal static string ClientKey(IPAddress? address)
    {
        if (address is null) return "unknown";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes(), 0, IPv6NetworkBytes)
            : address.ToString();
    }

    private static FixedWindowRateLimiterOptions PerMinute(int permits) => new()
    {
        PermitLimit = permits,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
    };
}
