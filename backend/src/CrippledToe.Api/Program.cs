using CrippledToe.Api;
using System.Text.Json;
using System.Text.Json.Serialization;
using CrippledToe.News;
using CrippledToe.Portfolio;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

// The app runs on the same machine for now (desktop, or the web build in a local browser).
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .SetIsOriginAllowed(origin => Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.IsLoopback)
    .WithMethods("GET")
    .AllowAnyHeader()));

// Bitvavo key: dotnet user-secrets (see backend/README.md). Without one, /api/portfolio says "not connected".
builder.Services.AddPortfolio(builder.Configuration);

// Phase 5 adds the news endpoints; the reader is registered now so its settings load and validate.
builder.Services.AddNewsReader(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json
}

app.MapHealthChecks("/health");
app.MapInfoEndpoints();
app.MapPortfolioEndpoints();

await app.RunAsync();

/// <summary>Entry point, public so the tests can host the app with WebApplicationFactory.</summary>
public partial class Program;
