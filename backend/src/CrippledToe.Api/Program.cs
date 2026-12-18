using CrippledToe.Api;
using CrippledToe.News;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

// Phase 5 adds the news endpoints; the reader is registered now so its settings load and validate.
builder.Services.AddNewsReader(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json
}

app.MapHealthChecks("/health");
app.MapInfoEndpoints();

await app.RunAsync();

/// <summary>Entry point, public so the tests can host the app with WebApplicationFactory.</summary>
public partial class Program;
