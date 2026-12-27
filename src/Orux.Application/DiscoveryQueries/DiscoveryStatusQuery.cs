namespace Orux.Application.DiscoveryQueries;

/// <summary>Requests discovery status data.</summary>
public sealed record DiscoveryStatusQuery(long Offset)
    : IQuery<object>;

internal sealed class DiscoveryStatusHandler(
    DiscoveryBudgetAvailableReader discoveryBudgetAvailableReader,
    IDiscoveryReader discoveryReader,
    ILedgerReader ledgerReader,
    BudgetPolicy Budget,
    DiscoveryCycle ledger)
    : IQueryHandler<DiscoveryStatusQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(DiscoveryStatusQuery message, CancellationToken cancellation)
    {
        long offset = message.Offset;
        lock (ledgerReader.Sync)
        {
            if (ledger.DiscoveryRevision() is not { } active)
                return Result<object>.Success(new { configured = false });
            int hourly = Convert.ToInt32(discoveryReader.ReadSaveDiscovery());
            return Result<object>.Success(new
            {
                configured = true,
                intake = discoveryReader.ReadAgentIntake(),
                active.Workflow,
                active.Version,
                paused = discoveryReader.ReadDiscoveryStatusPaused() is 1L,
                hourly = hourly < 0 ? (int?)null : hourly,
                budgetAvailable =
                    discoveryBudgetAvailableReader.Read(new DiscoveryBudgetAvailableQuery(
                            hourly)) && Budget.WeeklyAvailable(),
                overflow = discoveryReader.ReadDiscoveryStatus(),
                items =
                    discoveryReader.DiscoveryStatus(Math.Max(0, offset))
                        .Select(r => new
                        {
                            id = r.Id,
                            origin = r.Origin,
                            reason = r.Reason,
                            subject = r.Subject,
                            reference = r.Reference,
                            revision = r.Revision,
                            parent = r.Parent,
                            state = r.State,
                            attempts = r.Attempts,
                            runId = r.Run,
                            detail = r.Detail,
                            created = r.Created,
                            due = r.Due,
                            continuation = r.Step,
                            failures = r.Failures,
                            priority = r.Priority,
                            opportunity = r.Opportunity,
                            decision = r.Decision,
                        }).ToList(),
            });
        }
    }
}
