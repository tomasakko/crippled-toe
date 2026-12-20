namespace CrippledToe.Picks;

public enum RulesProfile
{
    Starter,
    RiskTaker,
    Custom,
}

public enum BudgetPeriod
{
    Month,
    Week,

    /// <summary>No fixed budget: picks follow the smallest buy and the caps only.</summary>
    None,
}

public enum BuyFrequency
{
    Week,
    Month,
}

/// <summary>
/// The user's own money rules from the setup questions. Every suggested amount stays inside them.
/// </summary>
/// <param name="BigCoinSharePercent">Share of the budget for big coins (Bitcoin, Ethereum); the rest goes to small coins.</param>
/// <param name="MaxPerCoinPercent">No coin may grow past this share of the money in coins plus this period's budget.</param>
/// <param name="MinBuyEur">Suggestions below this are dropped, so fees don't eat them.</param>
/// <param name="SteadyBuying">Buy a fixed bit of the big coins on a schedule, whatever the news.</param>
/// <param name="CoolDown">Don't suggest a coin that rose <paramref name="CoolDownJumpPercent"/> or more in a day.</param>
/// <param name="MaxPerPickPercent">One pick never uses more than this share of the budget.</param>
public sealed record MoneyRules(
    RulesProfile Profile,
    BudgetPeriod BudgetPeriod,
    decimal BudgetEur,
    int BigCoinSharePercent,
    int MaxPerCoinPercent,
    decimal MinBuyEur,
    bool SteadyBuying,
    BuyFrequency SteadyBuyingFrequency,
    bool CoolDown,
    int CoolDownJumpPercent,
    int MaxPerPickPercent)
{
    public const decimal MaxBudgetEur = 1_000_000m;

    public static readonly MoneyRules Starter = new(
        RulesProfile.Starter, BudgetPeriod.Month, 100m, BigCoinSharePercent: 80, MaxPerCoinPercent: 30, MinBuyEur: 10m,
        SteadyBuying: true, BuyFrequency.Week, CoolDown: true, CoolDownJumpPercent: 15, MaxPerPickPercent: 20);

    public static readonly MoneyRules RiskTaker = new(
        RulesProfile.RiskTaker, BudgetPeriod.Month, 500m, BigCoinSharePercent: 40, MaxPerCoinPercent: 60, MinBuyEur: 50m,
        SteadyBuying: false, BuyFrequency.Week, CoolDown: false, CoolDownJumpPercent: 25, MaxPerPickPercent: 100);

    public bool HasBudget => BudgetPeriod != BudgetPeriod.None;

    /// <summary>What is wrong with these rules, or null when they are fine.</summary>
    public string? Problem() => this switch
    {
        _ when !Enum.IsDefined(Profile) || !Enum.IsDefined(BudgetPeriod) || !Enum.IsDefined(SteadyBuyingFrequency) =>
            "Unknown profile, budget period or buying frequency.",
        { HasBudget: true, BudgetEur: <= 0 or > MaxBudgetEur } => $"The budget must be between €1 and €{MaxBudgetEur:N0}.",
        { BigCoinSharePercent: < 0 or > 100 } => "The big coin share must be between 0% and 100%.",
        { MaxPerCoinPercent: < 1 or > 100 } => "The max in one coin must be between 1% and 100%.",
        { MinBuyEur: < 1 or > MaxBudgetEur } => "The smallest buy must be at least €1.",
        { CoolDownJumpPercent: < 1 or > 1000 } => "The cool-down jump must be between 1% and 1000%.",
        { MaxPerPickPercent: < 1 or > 100 } => "The max per suggestion must be between 1% and 100%.",
        _ => null,
    };
}
