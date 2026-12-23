using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace CrippledToe.Api;

/// <summary>Login settings, bound from <c>Auth</c>.</summary>
internal sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>
    /// The one password of this personal backend (user secrets or <c>Auth__Password</c>). Without it the backend
    /// is in setup mode: only this machine may use it, without login.
    /// </summary>
    public string? Password { get; set; }

    /// <summary>How long a login stays valid on a device.</summary>
    public TimeSpan SessionLifetime { get; set; } = TimeSpan.FromDays(90);

    public bool HasPassword => !string.IsNullOrEmpty(Password);
}

/// <summary>What <c>POST /api/auth/login</c> takes and gives.</summary>
internal sealed record LoginRequest(string? Password);

internal sealed record LoginResult(string Token, DateTimeOffset ExpiresAt);

internal sealed record AuthStatus(bool PasswordSet, bool SignedIn);

/// <summary>
/// Issues and checks session tokens: a Data Protection payload with an expiry and a fingerprint of the password,
/// so changing the password signs every device out.
/// </summary>
internal sealed class SessionTokens(IDataProtectionProvider protection, IOptions<AuthOptions> options, TimeProvider clock)
{
    private readonly ITimeLimitedDataProtector _protector =
        protection.CreateProtector("CrippledToe.Sessions.v1").ToTimeLimitedDataProtector();

    public bool IsPasswordCorrect(string? password) =>
        options.Value.HasPassword && password is not null &&
        CryptographicOperations.FixedTimeEquals(Hash(password), Hash(options.Value.Password!));

    public LoginResult Issue()
    {
        var expiresAt = clock.GetUtcNow() + options.Value.SessionLifetime;
        return new LoginResult(_protector.Protect(Fingerprint(), expiresAt), expiresAt);
    }

    public bool IsValid(string token)
    {
        if (!options.Value.HasPassword) return false;
        try
        {
            var payload = _protector.Unprotect(token, out var expiresAt);
            return expiresAt > clock.GetUtcNow() &&
                CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(payload), Encoding.UTF8.GetBytes(Fingerprint()));
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private string Fingerprint() => Convert.ToHexString(Hash("session:" + options.Value.Password));

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}

/// <summary>
/// "Bearer &lt;token&gt;" from the Authorization header, or <c>access_token</c> in the query for the SignalR hub
/// (browsers can't set headers on WebSockets). In setup mode (no password yet) only loopback calls get in, and no other websites.
/// </summary>
internal sealed class SessionAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> schemeOptions,
    ILoggerFactory logger,
    UrlEncoder encoder,
    SessionTokens tokens,
    ICorsPolicyProvider cors,
    IOptions<AuthOptions> auth) : AuthenticationHandler<AuthenticationSchemeOptions>(schemeOptions, logger, encoder)
{
    public const string SchemeName = "Session";
    private const string BearerPrefix = "Bearer ";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!auth.Value.HasPassword)
        {
            return IsLoopback(Context.Connection) && await IsFromOwnAppAsync().ConfigureAwait(false)
                ? Success("local")
                : AuthenticateResult.Fail("Set a password first (see backend/README.md, \"Login\").");
        }

        var token = BearerToken() ?? HubToken();
        if (token is null) return AuthenticateResult.NoResult();
        return tokens.IsValid(token) ? Success("owner") : AuthenticateResult.Fail("The login has expired or is not valid.");
    }

    /// <summary>Browsers don't apply CORS to WebSockets, so any website could open the price hub on this machine.</summary>
    private async Task<bool> IsFromOwnAppAsync()
    {
        var origin = Request.Headers.Origin.ToString();
        if (origin.Length == 0) return true; // not from a browser page
        var policy = await cors.GetPolicyAsync(Context, policyName: null).ConfigureAwait(false);
        return policy?.IsOriginAllowed(origin) == true;
    }

    private string? BearerToken()
    {
        string? header = Request.Headers.Authorization;
        return header is not null && header.StartsWith(BearerPrefix, StringComparison.Ordinal) ? header[BearerPrefix.Length..].Trim() : null;
    }

    private string? HubToken() =>
        Request.Path.StartsWithSegments(PriceHub.Path) ? Request.Query["access_token"].FirstOrDefault() : null;

    private static AuthenticateResult Success(string name) =>
        AuthenticateResult.Success(new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], SchemeName)), SchemeName));

    private static bool IsLoopback(ConnectionInfo connection) =>
        connection.RemoteIpAddress is { } ip && System.Net.IPAddress.IsLoopback(ip);
}

internal static class AuthSetup
{
    public static IServiceCollection AddApiAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AuthOptions>().Bind(configuration.GetSection(AuthOptions.SectionName));
        services.AddSingleton<SessionTokens>();
        services.AddAuthentication(SessionAuthHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthHandler>(SessionAuthHandler.SchemeName, null);
        // Deny by default: every endpoint needs a login unless it opts out with AllowAnonymous.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").AllowAnonymous();

        group.MapPost("/login", (LoginRequest body, SessionTokens tokens, IOptions<AuthOptions> auth) =>
            {
                if (!auth.Value.HasPassword)
                {
                    return Results.Problem("No password is set on the backend yet (see backend/README.md, \"Login\").", statusCode: StatusCodes.Status409Conflict);
                }
                return tokens.IsPasswordCorrect(body.Password)
                    ? Results.Ok(tokens.Issue())
                    : Results.Problem("That password is not right.", statusCode: StatusCodes.Status401Unauthorized);
            })
            .RequireRateLimiting(ApiSecurity.CredentialsPolicy)
            .WithName("Login")
            .WithSummary("Swaps the backend password for a session token (valid 90 days). Send it as \"Authorization: Bearer <token>\".");

        group.MapGet("/status", async (HttpContext context, IOptions<AuthOptions> auth) =>
            {
                var result = await context.AuthenticateAsync(SessionAuthHandler.SchemeName).ConfigureAwait(false);
                return new AuthStatus(auth.Value.HasPassword, result.Succeeded);
            })
            .WithName("GetAuthStatus")
            .WithSummary("Whether a password is set and whether this request is signed in.");

        return app;
    }
}
