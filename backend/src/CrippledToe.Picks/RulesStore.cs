using CrippledToe.Core.Storage;

namespace CrippledToe.Picks;

/// <summary>The saved money rules.</summary>
public interface IRulesStore
{
    /// <summary>The saved rules, or null before the user went through setup.</summary>
    MoneyRules? Read();

    /// <exception cref="ArgumentException">The rules are out of range.</exception>
    void Save(MoneyRules rules);
}

internal sealed class RulesStore(IValueStore store) : IRulesStore
{
    public const string StoreName = "rules";

    private readonly IStoredValue<MoneyRules?> _rules = store.Open<MoneyRules?>(StoreName, () => null);

    public MoneyRules? Read() => _rules.Read();

    public void Save(MoneyRules rules)
    {
        if (rules.Problem() is { } problem) throw new ArgumentException(problem, nameof(rules));
        _rules.Update(_ => rules);
    }
}
