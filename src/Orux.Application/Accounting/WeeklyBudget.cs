namespace Orux.Application.Accounting;

/// <summary>Sets the shared Monday UTC inference allowance for this installation.</summary>
/// <param name="Tokens">Provider input plus output, including subsets once.</param>
/// <param name="Gbp">Calculated GBP ceiling, in increments of one billionth of a pound.</param>
/// <param name="Models">Operator attestations about enforced provider limits and rates.</param>
/// <param name="OperatingTokens">Combined tokens for new stimulus admission.</param>
/// <param name="OperatingGbp">Calculated GBP for new stimulus admission.</param>
public sealed record WeeklyBudget(
    long? Tokens = null,
    decimal? Gbp = null,
    BudgetModel[]? Models = null,
    long? OperatingTokens = null,
    decimal? OperatingGbp = null)
{
    /// <summary>Indicates whether operating applies.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Operating => OperatingTokens != null || OperatingGbp != null;

    /// <summary>Rejects ambiguous, unsupported or incomplete strict policies.</summary>
    public void Validate()
    {
        if (!Operating && Tokens == null && Gbp == null)
            throw new InvalidDataException("Missing weekly inference allowance");
        ValidatePair(Tokens, Gbp);
        ValidatePair(OperatingTokens, OperatingGbp);
        if (Models is not { Length: > 0 and <= 128 })
            throw new InvalidDataException("Missing weekly provider bounds");
        bool priced = Gbp.HasValue || OperatingGbp.HasValue;
        var bindings = new HashSet<(string, string)>();
        foreach (BudgetModel model in Models)
        {
            if (model == null || !model.Valid(priced)
                || !bindings.Add((model.Provider, model.Model)))
                throw new InvalidDataException("Invalid weekly model bounds, price or binding");
        }
    }

    private static void ValidatePair(long? tokens, decimal? gbp)
    {
        if (tokens is < 0 or > 1000000000000 || gbp is < 0 or > 1000000)
            throw new InvalidDataException("Invalid weekly inference allowance");
        if (gbp is decimal amount && decimal.Round(amount, 9) != amount)
            throw new InvalidDataException("Unsupported weekly price precision");
    }
}

/// <summary>Identifies a trusted model endpoint and its per-request token guarantees.</summary>
/// <param name="Provider">Exact provider identity in the activity binding.</param>
/// <param name="Model">Exact provider model name.</param>
/// <param name="InputBound">Enforced upper bound including framing and tools.</param>
/// <param name="OutputBound">Maximum output, including reasoning tokens.</param>
/// <param name="PriceVersion">Operator rate card revision.</param>
/// <param name="InputPerMillion">GBP per million input tokens, including cached input.</param>
/// <param name="OutputPerMillion">GBP per million output tokens, including reasoning.</param>
public sealed record BudgetModel(
    string Provider,
    string Model,
    int InputBound,
    int OutputBound,
    string? PriceVersion = null,
    decimal? InputPerMillion = null,
    decimal? OutputPerMillion = null)
{
    internal bool Valid(bool priced)
    {
        if (string.IsNullOrWhiteSpace(Provider) || string.IsNullOrWhiteSpace(Model)
            || InputBound is < 1 or > 100000000 || OutputBound is < 1 or > 100000000)
            return false;
        if (!priced && (InputPerMillion, OutputPerMillion, PriceVersion) == (null, null, null))
            return true;
        return !string.IsNullOrWhiteSpace(PriceVersion) && PriceVersion.Length <= 100
            && Rate(InputPerMillion) && Rate(OutputPerMillion);
    }

    private static bool Rate(decimal? rate) =>
        rate is >= 0 and <= 1000000 && decimal.Round(rate.Value, 3) == rate;
}
