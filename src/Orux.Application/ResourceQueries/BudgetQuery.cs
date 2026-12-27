using static Orux.Application.Ledger.LedgerAccounting;

namespace Orux.Application.ResourceQueries;

internal sealed record BudgetQuery()
    : IQuery<object>;

internal sealed class BudgetHandler(
    IUsageReader usageReader,
    ILedgerReader ledgerReader,
    TimeProvider clock,
    LedgerAccounting ledger)
    : ISyncQueryHandler<BudgetQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(BudgetQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            if (ledger.Limits.Weekly is not { } policy)
                return Result<object>.Success(new { enabled = false });
            Balance b = ledger.ReadBalance(ledger.Period());
            return Result<object>.Success(new
            {
                enabled = true,
                scope = "installation",
                resetAt = DateTimeOffset.FromUnixTimeSeconds(b.Period + Week),
                requests = b.Calls,
                recentRequests = usageReader.ReadBudget(
                                b.Period,
                                clock.GetUtcNow().AddHours(-1).ToString("O")),
                policy = policy.Operating ? "operating" : "strict",
                operatingTokens = policy.OperatingTokens,
                operatingGbp = policy.OperatingGbp,
                operatingRemainingTokens = policy.OperatingTokens - b.Used - b.Held,
                operatingRemainingGbp = b.Unpriced == 0
                    ? policy.OperatingGbp - (b.Cost + b.Reserved) / (decimal)Scale : null,
                overdrawnTokens = Math.Max(0, b.Used - (policy.OperatingTokens ?? b.Used)),
                overdrawnGbp = Math.Max(
                    0,
                    (b.Cost / (decimal)Scale - policy.OperatingGbp) ?? 0),
                held = ledger.HeldWork(),
                tokens = policy.Tokens,
                usedTokens = b.Used,
                reservedTokens = b.Held,
                remainingTokens = b.Tokens(policy),
                gbp = policy.Gbp,
                calculatedGbp = b.Unpriced == 0 ? b.Cost / (decimal?)Scale : null,
                reservedGbp = b.Unpriced == 0 ? b.Reserved / (decimal?)Scale : null,
                remainingGbp = b.Unpriced == 0 ? b.Money(policy) / (decimal)Scale : null,
                uncertain = b.Unknown,
                uncertainTokensHeld = b.UnknownTokens,
                uncertainGbpHeld = b.Unpriced == 0 ? b.UnknownCost / (decimal?)Scale : null,
                estimatedTokens = (long?)null,
                restriction = b.Restriction(policy),
                limits = new { ledger.Limits.Tools, ledger.Limits.Calls, ledger.Limits.Activities },
            });
        }
    }
}
