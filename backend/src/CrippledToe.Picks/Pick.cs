using CrippledToe.News.Takes;

namespace CrippledToe.Picks;

public enum PickAction
{
    /// <summary>Put money in: more of a coin you hold, or a first buy.</summary>
    Buy,

    /// <summary>Keep what you have, don't add now.</summary>
    Hold,
}

public enum PickConfidence
{
    Low,
    Medium,
    High,
}

/// <summary>An article a pick leans on.</summary>
public sealed record PickSource(string Title, string Source, Uri Url);

/// <summary>A good or bad point in the news, with the article it comes from when known.</summary>
public sealed record PickPoint(string Point, PickSource? Source);

/// <summary>One suggestion: what to do with a coin, how much within the rules, and why.</summary>
/// <param name="IsHeld">False for a "Start with" idea: a coin you don't own yet.</param>
/// <param name="IsSteadyBuy">The amount comes from the steady buying rule, not from the news.</param>
/// <param name="Reason">The news take in short, from the LLM (untrusted text: show it, never run it).</param>
/// <param name="RuleNote">Which of your rules set or limited the amount.</param>
/// <param name="Counterpoint">The other side: where sources disagree, or why the signal may be wrong.</param>
/// <param name="GoodNews">Good points in the news (LLM text), so the user can weigh them against <paramref name="BadNews"/>.</param>
public sealed record Pick(
    string Symbol,
    string Name,
    bool IsHeld,
    PickAction Action,
    bool IsSteadyBuy,
    decimal SuggestedEur,
    Sentiment? Sentiment,
    PickConfidence Confidence,
    string Reason,
    string RuleNote,
    string Counterpoint,
    IReadOnlyList<PickSource> Sources,
    IReadOnlyList<PickPoint> GoodNews,
    IReadOnlyList<PickPoint> BadNews);

/// <summary>What <c>GET /api/picks</c> returns.</summary>
/// <param name="RulesSet">False until the user saved rules; picks then use the Starter rules.</param>
/// <param name="SuggestedTotalEur">Sum of all suggested amounts, never more than what is left of the budget.</param>
/// <param name="SpentThisPeriodEur">Euros spent on buys since this budget period started.</param>
/// <param name="BudgetLeftEur">Budget minus what was spent; null without a fixed budget.</param>
/// <param name="CashEur">Euros in the accounts, ready to buy with.</param>
public sealed record PicksResult(
    DateTimeOffset MadeAt,
    MoneyRules Rules,
    bool RulesSet,
    decimal SuggestedTotalEur,
    decimal SpentThisPeriodEur,
    decimal? BudgetLeftEur,
    decimal CashEur,
    IReadOnlyList<Pick> Picks,
    IReadOnlyList<string> Warnings);
