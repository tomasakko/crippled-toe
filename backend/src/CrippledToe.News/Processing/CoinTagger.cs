using System.Text.RegularExpressions;

namespace CrippledToe.News.Processing;

/// <summary>Finds which coins a piece of text is about.</summary>
/// <remarks>
/// Names and aliases match as whole words in any case ("bitcoin", "Bitcoin's").
/// Tickers match only in upper case, optionally with a "$" ("BTC", "$SOL"), so "ada" or "sol"
/// inside ordinary text never counts.
/// </remarks>
internal sealed class CoinTagger
{
    private readonly List<(string Symbol, Regex Pattern)> _patterns;

    public CoinTagger(IEnumerable<Coin> coins)
    {
        _patterns = coins.Select(c => (c.Symbol, Build(c))).ToList();
    }

    public IReadOnlyList<string> Tag(params string?[] texts)
    {
        var text = string.Join(" \n ", texts.Where(t => !string.IsNullOrEmpty(t)));
        return _patterns.Where(p => p.Pattern.IsMatch(text)).Select(p => p.Symbol).ToList();
    }

    private static Regex Build(Coin coin)
    {
        var names = new[] { coin.Name }.Concat(coin.Aliases)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => Regex.Escape(n.Trim()));
        const string Before = @"(?<![\p{L}\p{N}])";
        const string After = @"(?![\p{L}\p{N}])";
        var pattern = $"{Before}(?i:{string.Join("|", names)}){After}"
                    + $"|{Before}\\$?{Regex.Escape(coin.Symbol.ToUpperInvariant())}{After}";
        return new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    }
}
