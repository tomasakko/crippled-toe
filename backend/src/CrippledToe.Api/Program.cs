using CrippledToe.Alerts;
using CrippledToe.Api;
using System.Text.Json;
using System.Text.Json.Serialization;
using CrippledToe.News;
using CrippledToe.Portfolio;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddApiSecurity();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

// The app runs on the same machine for now (desktop, or the web build in a local browser).
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .SetIsOriginAllowed(origin => Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.IsLoopback)
    .WithMethods("GET", "POST", "PUT", "DELETE")
    .AllowAnyHeader()));

// Exchange keys: entered in the app (stored encrypted, see backend/README.md) or set with dotnet user-secrets.
// A fixed application name keeps the Data Protection key ring, and so the stored keys, readable across runs.
builder.Services.AddDataProtection().SetApplicationName("CrippledToe");
builder.Services.AddPortfolio(builder.Configuration);

// Live prices: Bitvavo's public WebSocket (or a simulation, LivePrices:Source=Simulated) pushed to the app over SignalR.
builder.Services.AddLivePrices(builder.Configuration);
builder.Services.AddSignalR().AddJsonProtocol(o =>
    o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddHostedService<PriceBroadcaster>();

// Price alerts: checked against live prices, sent by FCM push (Push:Fcm) and to the open app over SignalR.
builder.Services.AddPriceAlerts(builder.Configuration);
builder.Services.AddSingleton<IAlertNotifier, HubAlertNotifier>();

// News per coin from free RSS feeds, with a Claude Haiku take (Takes:Source=Demo fakes it without a key).
builder.Services.AddCoinNews(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseApiSecurity();
app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json
}

app.MapHealthChecks("/health");
app.MapInfoEndpoints();
app.MapPortfolioEndpoints();
app.MapExchangeEndpoints();
app.MapNewsEndpoints();
app.MapAlertEndpoints();
app.MapHub<PriceHub>(PriceHub.Path);

await app.RunAsync();

/// <summary>Entry point, public so the tests can host the app with WebApplicationFactory.</summary>
public partial class Program;
