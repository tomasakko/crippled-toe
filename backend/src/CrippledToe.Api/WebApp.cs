using Microsoft.AspNetCore.ResponseCompression;

namespace CrippledToe.Api;

/// <summary>
/// Serves the web version of the app from <c>wwwroot</c>, on the same address as the API. deploy.bat puts it there;
/// without it (e.g. on your own PC) nothing is served.
/// </summary>
internal static class WebApp
{
    // Flutter compiles WebAssembly and sets inline styles; letters missing from the bundled fonts come from Google Fonts.
    private const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data: blob:; connect-src 'self' https://fonts.gstatic.com; " +
        "object-src 'none'; base-uri 'self'; form-action 'none'; frame-ancestors 'none'";

    // File names stay the same between versions, so the browser asks each time whether its copy is still current.
    private const string RevalidateEveryTime = "no-cache";

    public static IServiceCollection AddWebApp(this IServiceCollection services) =>
        services.AddResponseCompression(o =>
        {
            o.EnableForHttps = true;
            o.MimeTypes = [.. ResponseCompressionDefaults.MimeTypes, "application/wasm", "font/ttf"];
        });

    public static WebApplication UseWebApp(this WebApplication app)
    {
        // Only the public files: compressing API answers over https could leak secrets in them (BREACH).
        app.UseWhen(context => !IsApiCall(context.Request.Path), files => files
            .UseResponseCompression()
            .UseDefaultFiles()
            .UseStaticFiles(new StaticFileOptions
            {
                OnPrepareResponse = file =>
                {
                    var headers = file.Context.Response.Headers;
                    headers.ContentSecurityPolicy = ContentSecurityPolicy;
                    headers.CacheControl = RevalidateEveryTime;
                },
            }));
        return app;
    }

    private static bool IsApiCall(PathString path) => path.StartsWithSegments("/api") || path.StartsWithSegments(PriceHub.Path);
}
