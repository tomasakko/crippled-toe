using CrippledToe.News;
using CrippledToe.News.Takes;
using CrippledToe.Portfolio;
using CrippledToe.Portfolio.Exchanges;
using Microsoft.Extensions.Logging;

namespace CrippledToe.Picks;

/// <summary>The pick history with how the picks did. What <c>GET /api/picks/history</c> returns.</summary>
/// <param name="Judged">Picks old enough to judge; <paramref name="Right"/> of them went the way they said.</param>
public sealed record PickHistory(int Judged, int Right, IReadOnlyList<PickOutcome> Recent);

public interface IPicksService
{
    Task<PicksResult> GetAsync(CancellationToken ct = default);

    Task<PickHistory> GetHistoryAsync(CancellationToken ct = default);
}

/// <summary>
/// Gathers holdings, prices and news takes for your coins plus the well-known ones, and lets
/// <see cref="PickEngine"/> turn them into amounts. Results are cached, since news takes are slow to make.
/// </summary>
internal sealed partial class PicksService(
    IRulesStore rules,
    IPortfolioService portfolio,
    IPriceSource prices,
    ICoinNews news,
    IPickLog log,
    TimeProvider clock,
    ILogger<PicksService> logger) : IPicksService, IDisposable
{
    public static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(15);
    public const int MaxCoins = 12;
    public const int MaxRecentHistory = 100;
    private const int ParallelNewsReads = 2;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private (MoneyRules Rules, PicksResult Result)? _cached;

    public async Task<PicksResult> GetAsync(CancellationToken ct = default)
    {
        var saved = rules.Read();
        var current = saved ?? MoneyRules.Starter;
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_cached is { } c && c.Rules == current && c.Result.MadeAt + CacheFor > clock.GetUtcNow())
            {
                return c.Result with { RulesSet = saved is not null };
            }
            var result = await MakeAsync(current, saved is not null, ct).ConfigureAwait(false);
            _cached = (current, result);
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    public async Task<PickHistory> GetHistoryAsync(CancellationToken ct = default)
    {
        var all = log.All();
        var quotes = await QuotesAsync(all.Select(p => p.Symbol).Distinct().ToList(), [], ct).ConfigureAwait(false);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var outcomes = all
            .Select(p => PickLog.Judge(p, quotes.TryGetValue(p.Symbol, out var q) ? q.PriceEur : null, today))
            .ToList();
        var judged = outcomes.Where(o => o.WasRight is not null).ToList();
        return new PickHistory(judged.Count, judged.Count(o => o.WasRight == true), [.. outcomes.AsEnumerable().Reverse().Take(MaxRecentHistory)]);
    }

    private async Task<PicksResult> MakeAsync(MoneyRules current, bool rulesSet, CancellationToken ct)
    {
        var warnings = new List<string>();
        var holdings = await HoldingsAsync(warnings, ct).ConfigureAwait(false);
        var symbols = holdings.Keys
            .Concat(KnownCoins.All.Select(c => c.Symbol))
            .Distinct(StringComparer.Ordinal)
            .Take(MaxCoins)
            .ToList();

        var quotes = await QuotesAsync(symbols, warnings, ct).ConfigureAwait(false);
        var newsBySymbol = await NewsAsync(symbols, warnings, ct).ConfigureAwait(false);

        var signals = symbols.Select(symbol => new CoinSignal(
                symbol,
                quotes.GetValueOrDefault(symbol)?.Name ?? KnownCoins.Find(symbol).Name,
                holdings.GetValueOrDefault(symbol),
                holdings.ContainsKey(symbol),
                quotes.GetValueOrDefault(symbol),
                newsBySymbol.GetValueOrDefault(symbol)))
            .ToList();

        var picks = PickEngine.Suggest(current, holdings.Values.Sum(), signals);
        log.Record(picks, quotes.ToDictionary(q => q.Key, q => q.Value.PriceEur, StringComparer.Ordinal));
        return new PicksResult(clock.GetUtcNow(), current, rulesSet, picks.Sum(p => p.SuggestedEur), picks, warnings);
    }

    /// <summary>Value in euros per coin held. An unreachable exchange gives a warning and counts as empty.</summary>
    private async Task<Dictionary<string, decimal>> HoldingsAsync(List<string> warnings, CancellationToken ct)
    {
        try
        {
            var snapshot = await portfolio.GetPortfolioAsync(ct).ConfigureAwait(false);
            warnings.AddRange(snapshot.Exchanges.Where(e => e.State == ExchangeState.Error).Select(e => $"{e.Name}: {e.Message}"));
            return snapshot.Holdings
                .Where(h => h.Amount > 0)
                .ToDictionary(h => h.Symbol, h => h.ValueEur ?? 0, StringComparer.Ordinal);
        }
        catch (ExchangeException ex)
        {
            warnings.Add($"Your holdings could not be read ({ex.Message}), so every coin counts as new.");
            return new(StringComparer.Ordinal);
        }
    }

    private async Task<IReadOnlyDictionary<string, CoinQuote>> QuotesAsync(List<string> symbols, List<string> warnings, CancellationToken ct)
    {
        if (symbols.Count == 0) return new Dictionary<string, CoinQuote>();
        try
        {
            return await prices.GetQuotesAsync(symbols, ct).ConfigureAwait(false);
        }
        catch (ExchangeException ex)
        {
            warnings.Add($"Prices could not be read ({ex.Message}), so cool-downs are not checked.");
            return new Dictionary<string, CoinQuote>();
        }
    }

    private async Task<Dictionary<string, CoinNews>> NewsAsync(IReadOnlyList<string> symbols, List<string> warnings, CancellationToken ct)
    {
        using var gate = new SemaphoreSlim(ParallelNewsReads);
        var reads = symbols.Select(async symbol =>
        {
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                return (Symbol: symbol, News: await news.GetAsync(symbol, ct).ConfigureAwait(false));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogNewsFailed(logger, symbol, ex);
                return (Symbol: symbol, News: (CoinNews?)null);
            }
            finally
            {
                gate.Release();
            }
        });
        var results = await Task.WhenAll(reads).ConfigureAwait(false);
        var failed = results.Where(r => r.News is null).Select(r => r.Symbol).ToList();
        if (failed.Count > 0) warnings.Add($"No news could be read for {string.Join(", ", failed)}.");
        return results.Where(r => r.News is not null).ToDictionary(r => r.Symbol, r => r.News!, StringComparer.Ordinal);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "News for {Symbol} failed while making picks")]
    private static partial void LogNewsFailed(ILogger logger, string symbol, Exception exception);
}
