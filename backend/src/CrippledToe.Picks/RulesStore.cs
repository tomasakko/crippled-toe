using CrippledToe.Core;
using Microsoft.Extensions.Options;

namespace CrippledToe.Picks;

/// <summary>The saved money rules, in <c>rules.json</c> in the data folder.</summary>
public interface IRulesStore
{
    /// <summary>The saved rules, or null before the user went through setup.</summary>
    MoneyRules? Read();

    /// <exception cref="ArgumentException">The rules are out of range.</exception>
    void Save(MoneyRules rules);
}

internal sealed class RulesStore(IOptions<StorageOptions> storage) : IRulesStore
{
    public const string FileName = "rules.json";

    private readonly JsonFile<MoneyRules?> _file = new(storage.Value.PathFor(FileName), () => null);

    public MoneyRules? Read() => _file.Read();

    public void Save(MoneyRules rules)
    {
        if (rules.Problem() is { } problem) throw new ArgumentException(problem, nameof(rules));
        _file.Update(_ => rules);
    }
}
