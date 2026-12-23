using CrippledToe.Picks;
using CrippledToe.Alerts;
using CrippledToe.Api;
using CrippledToe.Core;
using CrippledToe.Core.Storage;
using System.Text.Json;
using System.Text.Json.Serialization;
using CrippledToe.News;
using CrippledToe.Portfolio;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddApiSecurity(builder.Configuration);
builder.Services.AddWebApp();
builder.Services.AddApiAuth(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));

// Exchange keys: entered in the app (stored encrypted, see backend/README.md) or set with dotnet user-secrets.
// A fixed application name keeps the Data Protection key ring, and so the stored keys, readable across runs.
builder.Services.AddDataProtection().SetApplicationName("CrippledToe");

// Data: a built-in Postgres by default (Database:Mode), started below before anything reads it.
builder.Services.AddStorage(builder.Configuration);
builder.Services.AddDatabaseBackup(builder.Configuration);
builder.Services.AddPortfolio(builder.Configuration);
builder.Services.AddWalletAddresses(builder.Configuration);
builder.Services.AddWalletHistory(builder.Configuration);

// Live prices: the exchanges' public WebSockets (or a simulation, LivePrices:Source=Simulated) pushed to the app over SignalR.
builder.Services.AddLivePrices(builder.Configuration);
builder.Services.AddSignalR().AddJsonProtocol(o =>
    o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddHostedService<PriceBroadcaster>();

// Price alerts: checked against live prices, sent by FCM push (Push:Fcm), web push and to the open app over SignalR.
builder.Services.AddPriceAlerts(builder.Configuration);
builder.Services.AddSingleton<IAlertNotifier, HubAlertNotifier>();

// News per coin from free RSS feeds, with a Claude Haiku take (Takes:Source=Demo fakes it without a key),
// refreshed in the background (NewsRefresh) for your coins and the ones picks look at.
builder.Services.AddCoinNews(builder.Configuration);
builder.Services.AddPicks(builder.Configuration);

var app = builder.Build();
await app.Services.GetRequiredService<Database>().StartAsync(app.Lifetime.ApplicationStopping);

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // In Development unreadable JSON arrives here as an exception; it's still the caller's mistake, not a 500.
    StatusCodeSelector = ex => ex is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();
app.UseApiSecurity();
app.UseWebApp();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json
}

app.MapHealthChecks("/health").AllowAnonymous();
app.MapInfoEndpoints();
app.MapAuthEndpoints();
app.MapPortfolioEndpoints();
app.MapYearEndpoints();
app.MapExchangeEndpoints();
app.MapWalletEndpoints();
app.MapNewsEndpoints();
app.MapAlertEndpoints();
app.MapPicksEndpoints();
app.MapHub<PriceHub>(PriceHub.Path);

await app.RunAsync();

/// <summary>Entry point, public so the tests can host the app with WebApplicationFactory.</summary>
public partial class Program;
