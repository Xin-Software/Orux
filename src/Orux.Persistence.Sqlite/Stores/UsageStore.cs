using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class UsageStore(SqliteWriteContext db)
{
    internal AttemptsMap Attempts { get; } = new(db);
    internal BudgetWaitsMap BudgetWaits { get; } = new(db);
    internal OperatingAdmissionsMap OperatingAdmissions { get; } = new(db);
    internal OperatingPeriodsMap OperatingPeriods { get; } = new(db);
    internal OperatingHoldsMap OperatingHolds { get; } = new(db);
    internal WeeklyChargesMap WeeklyCharges { get; } = new(db);
    internal ModelEvidenceMap ModelEvidence { get; } = new(db);
    internal RecallReceiptsMap RecallReceipts { get; } = new(db);
    internal RecallDeliveriesMap RecallDeliveries { get; } = new(db);
    internal RecallAmbiguitiesMap RecallAmbiguities { get; } = new(db);
    internal void Report(string attempt, long? cached, long? reasoning, CacheWrites? writes)
    {
        if (Attempts.Report(
            attempt,
            cached,
            reasoning,
            writes?.Total,
            writes?.Short,
            writes?.Extended) != 1)
            throw new InvalidOperationException("settlement_conflict");
    }
}
