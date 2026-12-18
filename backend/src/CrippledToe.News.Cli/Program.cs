// Try the news reader from the command line:
//   dotnet run --project src/CrippledToe.News.Cli -- BTC ETH KAS
//   dotnet run --project src/CrippledToe.News.Cli -- BTC ETH KAS --out ../tools/llm-test/articles.json
// With --out it writes JSON in the shape tools/llm-test/run_test.py reads.
using System.Text.Encodings.Web;
using System.Text.Json;
using CrippledToe.News;
using Microsoft.Extensions.DependencyInjection;

string? outPath = null;
var symbols = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--out" && i + 1 < args.Length) outPath = args[++i];
    else symbols.Add(args[i]);
}
if (symbols.Count == 0) symbols.AddRange(["BTC", "ETH", "SOL", "ADA", "XRP", "KAS"]);

var coins = symbols.Select(KnownCoins.Find).ToList();
await using var services = new ServiceCollection().AddNewsReader().BuildServiceProvider();
var result = await services.GetRequiredService<INewsReader>().ReadAsync(coins);

Console.WriteLine($"Sources ({result.Sources.Count(s => s.Ok)}/{result.Sources.Count} ok):");
foreach (var s in result.Sources)
{
    Console.WriteLine($"  {(s.Ok ? "ok  " : "FAIL")} {s.Id,-24} {(s.Ok ? $"{s.ItemCount} items" : s.Error)}");
}

foreach (var coin in coins)
{
    var articles = result.ByCoin[coin.Symbol];
    Console.WriteLine();
    Console.WriteLine($"== {coin.Label}: {articles.Count} articles");
    foreach (var a in articles)
    {
        Console.WriteLine($"  {a.PublishedAt:dd MMM HH:mm}  {a.Source,-18} {a.Title}");
    }
}

if (outPath is not null)
{
    var json = coins.ToDictionary(c => c.Label, c => result.ByCoin[c.Symbol].Select(a => new
    {
        title = a.Title,
        source = a.Source,
        published = a.PublishedAt.ToString("yyyy-MM-ddTHH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture),
        url = a.Url.ToString(),
        summary = a.Summary,
        coins = a.Coins,
    }));
    await File.WriteAllTextAsync(outPath, JsonSerializer.Serialize(json, new JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    }));
    Console.WriteLine($"\nWrote {outPath}");
}
