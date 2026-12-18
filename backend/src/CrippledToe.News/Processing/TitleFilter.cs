using System.Text.RegularExpressions;

namespace CrippledToe.News.Processing;

/// <summary>Drops headlines that are not news, such as exchange price or converter pages.</summary>
internal sealed class TitleFilter(IEnumerable<string> blockedPatterns)
{
    private readonly List<Regex> _blocked = blockedPatterns
        .Select(p => new Regex(p, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))
        .ToList();

    public bool IsBlocked(string title) => _blocked.Any(r => r.IsMatch(title));
}
